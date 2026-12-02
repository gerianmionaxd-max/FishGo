using MobileApp.API.Models;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MobileApp.API.Models
{
    public class ConnectionTest
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        public string Message { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
    }
}