
using MongoDB.Driver;
using MobileApp.API.Models;

namespace MobileApp.API.Data
{
    public class MongoDbContext
    {
        public IMongoDatabase Database { get; }

        /// <summary>
        /// How long the driver waits for a server before giving up. Local
        /// connections use 5 s, remote (mongodb+srv) ones 20 s, and
        /// MongoDB:ServerSelectionTimeoutSeconds overrides both.
        /// </summary>
        public TimeSpan ServerSelectionTimeout { get; }

        public IMongoCollection<ConnectionTest> ConnectionTests { get; }

        public IMongoCollection<Seller> Sellers { get; }

        public IMongoCollection<Buyer> Buyers { get; }

        public IMongoCollection<Product> Products { get; }

        public IMongoCollection<Order> Orders { get; }

        public MongoDbContext(IConfiguration configuration)
        {
            var connectionString =
                configuration["MongoDB:ConnectionString"]
                ?? throw new InvalidOperationException(
                    "MongoDB connection string is missing.");

            var databaseName =
                configuration["MongoDB:DatabaseName"]
                ?? throw new InvalidOperationException(
                    "MongoDB database name is missing.");

            // The driver waits 30 seconds by default before admitting the server is
            // down, which made every request look like a hung API (and blew the
            // app's own 30 s HTTP timeout).
            //
            // How long is right depends on the target: a local mongod answers in
            // milliseconds, while a remote Atlas cluster pays for a DNS SRV lookup,
            // a TLS handshake and authentication on every cold connection. Five
            // seconds is honest for localhost and a false alarm for mongodb+srv, so
            // the value follows the target and stays overridable.
            int? configuredSeconds = int.TryParse(
                configuration["MongoDB:ServerSelectionTimeoutSeconds"],
                out int parsedSeconds) && parsedSeconds > 0
                    ? parsedSeconds
                    : null;

            TimeSpan selectionTimeout = TimeSpan.FromSeconds(
                configuredSeconds
                ?? (connectionString.StartsWith(
                        "mongodb+srv", StringComparison.OrdinalIgnoreCase)
                            ? 20
                            : 5));

            ServerSelectionTimeout = selectionTimeout;

            var settings = MongoClientSettings.FromConnectionString(connectionString);
            settings.ServerSelectionTimeout = selectionTimeout;
            settings.ConnectTimeout = selectionTimeout;

            var client = new MongoClient(settings);

            Database = client.GetDatabase(databaseName);

            ConnectionTests =
                Database.GetCollection<ConnectionTest>("ConnectionTests");

            Sellers =
                Database.GetCollection<Seller>("Sellers");

            Buyers = Database.GetCollection<Buyer>("Buyers");

            Products =
                Database.GetCollection<Product>("Products");

            Orders =
                Database.GetCollection<Order>("Orders");
        }
    }
}
