
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MongoDB.Driver;

namespace MobileApp.API.Data
{
    public class MongoDbHealthCheck : IHealthCheck
    {
        private readonly MongoDbContext _context;

        public MongoDbHealthCheck(MongoDbContext context)
        {
            _context = context;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await _context.Database
                    .RunCommandAsync<MongoDB.Bson.BsonDocument>(
                        new MongoDB.Bson.BsonDocument("ping", 1),
                        cancellationToken: cancellationToken);

                return HealthCheckResult.Healthy(
                    "MongoDB connection successful.");
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy(
                    "MongoDB connection failed.", ex);
            }
        }
    }
}
