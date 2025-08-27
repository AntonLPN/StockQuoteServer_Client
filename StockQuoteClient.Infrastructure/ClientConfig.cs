using System;
using System.IO;
using System.Xml.Linq;

namespace StockQuoteClient.Infrastructure;

public class ClientConfig
{
    public string MulticastAddress { get; private set; } = string.Empty;
    public int Port { get; private set; }

    public static ClientConfig Load(string filePath)
    {
        var configFilePath = Path.Combine(AppContext.BaseDirectory, filePath);

        if (!File.Exists(configFilePath))
        {
            throw new FileNotFoundException($"Config file '{configFilePath}' not found.");
        }

        try
        {
            var doc = XDocument.Load(configFilePath);
            var root = doc.Element("ClientConfiguration") ?? throw new InvalidDataException("Invalid configuration file format: missing 'ClientConfiguration' root element.");
            var multicastAddress = root.Element("MulticastAddress")?.Value;
            if (string.IsNullOrWhiteSpace(multicastAddress))
            {
                throw new InvalidDataException("Invalid configuration file: 'MulticastAddress' is missing or empty.");
            }

            var portElement = root.Element("Port")?.Value;
            if (!int.TryParse(portElement, out var port) || port < 1 || port > 65535)
            {
                throw new InvalidDataException("Invalid configuration file: 'Port' is missing, not a number, or out of range (1-65535).");
            }

            return new ClientConfig
            {
                MulticastAddress = multicastAddress,
                Port = port
            };
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException)
        {
            Console.WriteLine($"Error loading configuration: {ex.Message}");
            throw;
        }
    }
}
