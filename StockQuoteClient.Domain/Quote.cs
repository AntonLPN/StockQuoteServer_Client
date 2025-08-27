using System;

namespace StockQuoteClient.Domain;
/// <summary>
/// Для получения котировок с сервера.
/// </summary>
public struct Quote
{
    public readonly long SequenceNumber;
    public readonly double QuoteValue;

    public Quote(long sequenceNumber, double value)
    {
        SequenceNumber = sequenceNumber;
        QuoteValue = value;
    }
}
