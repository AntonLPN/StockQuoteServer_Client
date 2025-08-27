using StockQuoteClient.Domain;
using System.Net;
using System.Net.Sockets;

namespace StockQuoteClient.Infrastructure;

public class UdpQuoteReceiver : IDisposable
{
	private readonly UdpClient _udpClient;
	private readonly IPEndPoint _multicastEndPoint;

	public UdpQuoteReceiver(string multicastAddress, int port)
	{
		_multicastEndPoint = new IPEndPoint(IPAddress.Parse(multicastAddress), port);
		_udpClient = new UdpClient(port);
		_udpClient.JoinMulticastGroup(IPAddress.Parse(multicastAddress));
	}

	public async Task<Quote> ReceiveQuoteAsync(CancellationToken token)
	{
		var result = await _udpClient.ReceiveAsync(token);
		var buffer = result.Buffer;

		if (buffer.Length == 16)
		{
			var sequenceNumber = BitConverter.ToInt64(buffer, 0);
			var quoteValue = BitConverter.ToDouble(buffer, 8);
			return new Quote(sequenceNumber, quoteValue);
		}
		throw new InvalidDataException("Received packet has an incorrect size.");
	}

	public void Dispose()
	{
		_udpClient.DropMulticastGroup(IPAddress.Parse(_multicastEndPoint.Address.ToString()));
		_udpClient.Dispose();
	}
}
