using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace StockQuoteClient.Domain
{
	public class StatisticsCalculator
	{
		private const int BUCKET_SIZE = 1; //размер интервала для бакета
		private const int MAX_BUCKETS = 1_000_000; // максимальное количество бакетов
		private const int MAX_RECENT_QUOTES = 50000; //максимальный размер очереди

		private long _droppedQuotes = 0; // количество пропущенных котировок
		private long _lastSequenceNumber = -1; //порядковый номер последнего обработанного пакета
		private double _mean = 0; //текущее среднее арифметическое
		private double _m2 = 0; // вспомогательная переменная для разделеняи на части
		private long _totalQuotes = 0; // общее количество обработанных котировок
		private readonly object _syncRoot = new object();

		private readonly CountMinSketch _sketch = new CountMinSketch(depth: 5, width: 20000);//используется для аппроксимации частоты котировок  для расчета моды без неограниченного роста памяти
		private readonly ConcurrentQueue<double> _recentQuotes = new ConcurrentQueue<double>();//для моды.
		private SortedDictionary<int, long> _medianBuckets = new SortedDictionary<int, long>();//для аппроксимации медианы. Хранит "бакеты" (интервалы значений) в отсортированном порядке

		public long TotalQuotes => Interlocked.Read(ref _totalQuotes);//гарантия атомарности
		public long DroppedQuotes => Interlocked.Read(ref _droppedQuotes);

		//свойство для получения среднего значения
		// используем lock, так как _mean обновляется в другом потоке
		public double Mean
		{
			get
			{
				lock (_syncRoot)
				{
					return _mean;
				}
			}
		}
		/// <summary>
		/// Обработка котировок
		/// </summary>
		/// <param name="quote"></param>
		public void ProcessQuote(Quote quote)
		{
			// проверяем, были ли потеряны пакеты, сравнивая порядковые номера
			if (_lastSequenceNumber != -1 && quote.SequenceNumber > _lastSequenceNumber + 1)
			{
				Interlocked.Add(ref _droppedQuotes, quote.SequenceNumber - _lastSequenceNumber - 1);//увеличиваем счетчик потерянных пакетов

			}
			_lastSequenceNumber = quote.SequenceNumber;//обновляем порядковый номер последнего пакета

			Interlocked.Increment(ref _totalQuotes);

			//расчет среднего и стандартного отклонения.
			lock (_syncRoot)
			{
				//для инкрементального расчета среднего.
				var delta = quote.QuoteValue - _mean;
				_mean += delta / _totalQuotes;
				var delta2 = quote.QuoteValue - _mean;
				_m2 += delta * delta2;
			}

			_sketch.Increment(quote.QuoteValue);
			_recentQuotes.Enqueue(quote.QuoteValue);

			//Ограничиваем размер очереди, удаляя старые элементы.
			while (_recentQuotes.Count > MAX_RECENT_QUOTES)
			{
				_recentQuotes.TryDequeue(out _);
			}

			//вычисляем индекс бакета для текущего значения.
			var bucketIndex = (int)Math.Floor(quote.QuoteValue / BUCKET_SIZE);
			//блокируем доступ к SortedDictionary, так как он не потокобезопасен.
			lock (_medianBuckets)
			{
				if (!_medianBuckets.ContainsKey(bucketIndex))
				{
					// Если бакет новый и есть место, добавляем его.
					if (_medianBuckets.Count < MAX_BUCKETS)
					{
						_medianBuckets[bucketIndex] = 1;
					}
				}
				else
				{
					// Если бакет существует, увеличиваем его счетчик.
					_medianBuckets[bucketIndex]++;
				}
			}
		}

		//расчет стандартного отклонения.
		public double CalculateStandardDeviation()
		{
			lock (_syncRoot)
			{
				if (_totalQuotes <= 1) return 0;
				return Math.Sqrt(_m2 / (_totalQuotes - 1));
			}
		}

		//расчет моды.
		public double CalculateMode()
		{
			if (_recentQuotes.IsEmpty) return 0;

			var maxFrequency = -1;
			double modeValue = 0;

			var uniqueRecentQuotes = _recentQuotes.Distinct();
			//для каждого уникального значения в окне запрашиваем его частоту из Count-Min Sketch.
			foreach (var value in uniqueRecentQuotes)
			{
				var frequency = _sketch.EstimateFrequency(value);
				//находим самое частое значение.
				if (frequency > maxFrequency)
				{
					maxFrequency = frequency;
					modeValue = value;
				}
			}
			return modeValue;
		}

		//расчет аппроксимированной медианы.
		public double CalculateApproximateMedian()
		{
			if (TotalQuotes == 0) return 0;
			var medianTarget = TotalQuotes / 2;
			long accumulatedCount = 0;

			//блокируем доступ к словарю.
			lock (_medianBuckets)
			{
				//перебираем бакеты в отсортированном порядке
				foreach (var bucket in _medianBuckets)
				{
					accumulatedCount += bucket.Value;
					// находим бакет, в котором находится медиана
					if (accumulatedCount >= medianTarget)
					{
						// вычисляем середину этого бакета.
						var lowerBound = bucket.Key * BUCKET_SIZE;
						var upperBound = (bucket.Key + 1) * BUCKET_SIZE;
						return (lowerBound + upperBound) / 2.0;
					}
				}
			}
			return 0;
		}
	}
}