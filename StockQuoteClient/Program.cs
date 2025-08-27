using StockQuoteClient.Domain;
using StockQuoteClient.Infrastructure;
using System.Collections.Concurrent;

var dataQueue = new BlockingCollection<Quote>(new ConcurrentQueue<Quote>());
var cts = new CancellationTokenSource();

Console.WriteLine("Клиент запущен. Нажмите Enter, чтобы увидеть статистику, или ESC для выхода.");

try
{
	var config = ClientConfig.Load("ClientConfig.xml");
	var statsCalculator = new StatisticsCalculator();

	var receiverTask = Task.Run(async () =>
	{
		try
		{
			using var receiver = new UdpQuoteReceiver(config.MulticastAddress, config.Port);
			Console.WriteLine($"Ожидание данных на {config.MulticastAddress}:{config.Port}");

			while (!cts.Token.IsCancellationRequested)
			{
				var quote = await receiver.ReceiveQuoteAsync(cts.Token);
				dataQueue.Add(quote, cts.Token);
				//Console.Write($"\rDEBUG BEGIN Получение данных {quote.SequenceNumber} DEBUG ROW END.......");
			}
		}
		catch (OperationCanceledException)
		{
			// Нормальное завершение при отмене
		}
		catch (Exception ex)
		{
			Console.WriteLine($"Ошибка в потоке приёма данных: {ex.Message}");
		}
		finally
		{
			dataQueue.CompleteAdding();
			Console.WriteLine("\nПриём данных завершён.");
		}

	});

	var processingTask = Task.Run(() =>
	{
		try
		{
			foreach (var quote in dataQueue.GetConsumingEnumerable(cts.Token))
			{
				statsCalculator.ProcessQuote(quote);
			}
		}
		catch (OperationCanceledException) { }
		catch (Exception ex)
		{
			Console.WriteLine($"Ошибка в потоке обработки данных: {ex.Message}");
		}

	});


	while (true)
	{
		var key = Console.ReadKey(true);
		if (key.Key == ConsoleKey.Enter)
		{
			Console.WriteLine("\n--- Статистика ---");
			Console.WriteLine($"Всего получено котировок: {statsCalculator.TotalQuotes}");
			Console.WriteLine($"Потеряно котировок: {statsCalculator.DroppedQuotes}");
			Console.WriteLine($"Среднее арифметическое: {statsCalculator.Mean}");
			Console.WriteLine($"Стандартное отклонение: {statsCalculator.CalculateStandardDeviation()}");
			Console.WriteLine($"Мода: {statsCalculator.CalculateMode()}");
			Console.WriteLine($"Аппроксимированная медиана: {statsCalculator.CalculateApproximateMedian()}");
			Console.WriteLine("--------------------\n");
		}
		else if (key.Key == ConsoleKey.Escape)
		{
			cts.Cancel();
			await Task.WhenAll(receiverTask, processingTask);
			Console.WriteLine("Выход.");
			return;
		}
	}
}
catch (Exception ex)
{
	Console.WriteLine($"Критическая ошибка: {ex.Message}");
}
finally
{
	cts.Cancel();
	cts.Dispose();
}