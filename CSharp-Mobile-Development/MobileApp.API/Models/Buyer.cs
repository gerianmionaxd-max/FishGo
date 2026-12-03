using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
namespace MobileApp.API.Models;
public class Buyer
{
 [BsonId][BsonRepresentation(BsonType.ObjectId)] public string? Id {get;set;}
 public string FullName {get;set;} = string.Empty;
 public string Email {get;set;} = string.Empty;
 public string Phone {get;set;} = string.Empty;
 public string PasswordHash {get;set;} = string.Empty;

 // Optional profile picture, stored as a relative URL under wwwroot.
 public string? ProfileImageUrl {get;set;}
 public DateTime CreatedAt {get;set;} = DateTime.UtcNow;
}
