
using MongoDB.Driver;
using MobileApp.API.Models;

namespace MobileApp.API.Data
{
    public class MongoDbContext
    {
        public IMongoDatabase Database { get; }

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
            // app's own 30 s HTTP timeout). Five seconds is enough to tell the
            // difference between "slow" and "mongod is not running".
            var settings = MongoClientSettings.FromConnectionString(connectionString);
            settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);
            settings.ConnectTimeout = TimeSpan.FromSeconds(5);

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
