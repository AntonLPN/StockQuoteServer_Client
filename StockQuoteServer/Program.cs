using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Xml.Linq;
using System.Threading;
using System.Buffers.Binary;
using System.Runtime.InteropServices;

try
{
	var configFilePath = Path.Combine(AppContext.BaseDirectory, "ServerConfig.xml");
	if (!File.Exists(configFilePath))
	{
		throw new FileNotFoundException($"Config file '{configFilePath}' not found.");
	}

	var config = XDocument.Load(configFilePath).Root;
	if (config == null)
	{
		throw new FormatException("Invalid configuration file format.");
	}

	string multicastGroup = config.Element("MulticastGroup")!.Value;
	int port = int.Parse(config.Element("Port")!.Value);
	double minValue = double.Parse(config.Element("MinValue")!.Value);
	double maxValue = double.Parse(config.Element("MaxValue")!.Value);
	long dropFrequency = long.Parse(config.Element("DropFrequency")?.Value ?? "0");
	int sendDelayMs = int.Parse(config.Element("SendDelayMs")?.Value ?? "0");

	using (var udpClient = new UdpClient())
	{
		udpClient.MulticastLoopback = false;
		var multicastEndPoint = new IPEndPoint(IPAddress.Parse(multicastGroup), port);

		var random = new Random();
		long sequenceNumber = 0;
		var buffer = new byte[16]; // 8 bytes for sequence, 8 for quote

		Console.WriteLine("Сервер запущен. Отправка котировок...");
		Console.WriteLine($"Multicast-адрес: {multicastGroup}:{port}");
		Console.WriteLine($"Диапазон: [{minValue} - {maxValue}]");
		Console.WriteLine($"Отправка каждые {sendDelayMs} мс. Пропуск каждого {dropFrequency}-го пакета.");

		while (true)
		{
			double quote = minValue + random.NextDouble() * (maxValue - minValue);

			if (dropFrequency > 0 && sequenceNumber % dropFrequency == 0)
			{
				Console.WriteLine($"Пропущен пакет с номером {sequenceNumber}");
			}
			else
			{
				//В MemoryMarshal нет дополнительных выделений памяти, в сравнении с BitConverter.
				MemoryMarshal.Write(buffer.AsSpan(0, 8), ref sequenceNumber);
				MemoryMarshal.Write(buffer.AsSpan(8, 8), ref quote);

				udpClient.Send(buffer, buffer.Length, multicastEndPoint);
				Console.WriteLine($"Отправлено: {sequenceNumber}, Значение: {quote:F4}");
			}

			sequenceNumber++;

			if (sendDelayMs > 0)
			{
				Thread.Sleep(sendDelayMs);
			}
		}
	}
}
catch (Exception ex)
{
	Console.ForegroundColor = ConsoleColor.Red;
	Console.WriteLine($"Критическая ошибка: {ex.Message}");
	Console.ResetColor();
}