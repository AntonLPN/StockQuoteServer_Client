using System;
using System.Threading;

namespace StockQuoteClient.Domain
{
	/// <summary>
	/// Класс реализующий потокобезопасный алгоритм Count-Min Sketch.
	/// </summary>
	public class CountMinSketch
	{
		private readonly int _depth;
		private readonly int _width;
		private readonly int[,] _table;
		private readonly long[] _hashSeeds;

		public CountMinSketch(int depth, int width)
		{
			_depth = depth;
			_width = width;
			_table = new int[depth, width];
			_hashSeeds = new long[depth];

			var rng = new Random();
			for (int i = 0; i < depth; i++)
			{
				_hashSeeds[i] = rng.Next();
			}
		}

		private int Hash(double value, int seedIndex)
		{
			var bytes = BitConverter.GetBytes(value);
			ulong hash = 14695981039346656037UL;
			foreach (byte b in bytes)
			{
				hash ^= b;
				hash *= 1099511628211UL;
			}
			hash += (ulong)_hashSeeds[seedIndex];
			return (int)(hash % (ulong)_width);
		}

		// Потокобезопасный метод Increment
		public void Increment(double value)
		{
			for (int i = 0; i < _depth; i++)
			{
				var hashIndex = Hash(value, i);
				Interlocked.Increment(ref _table[i, hashIndex]);
			}
		}

		public int EstimateFrequency(double value)
		{
			var minFrequency = int.MaxValue;
			for (int i = 0; i < _depth; i++)
			{
				var hashIndex = Hash(value, i);
				if (_table[i, hashIndex] < minFrequency)
				{
					minFrequency = _table[i, hashIndex];
				}
			}
			return minFrequency;
		}
	}
}