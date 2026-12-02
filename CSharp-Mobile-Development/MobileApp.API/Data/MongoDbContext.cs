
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

            var client = new MongoClient(connectionString);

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
