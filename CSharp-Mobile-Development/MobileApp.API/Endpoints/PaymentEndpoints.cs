
using MobileApp.API.Data;
using MobileApp.API.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MobileApp.API.Endpoints;

/// <summary>
/// Manual GCash settlement, the part a payment gateway would normally do.
///
/// Buyer pays the seller's own GCash number (shown on the order), uploads the
/// reference and an optional screenshot, and the seller approves or rejects it
/// after checking their GCash history. Cash on Delivery is marked paid by the
/// seller when the cash is in hand.
/// </summary>
public static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this WebApplication app)
    {
        // ==========================================
        // BUYER: SUBMIT GCASH PROOF
        // ==========================================

        app.MapPost("/api/orders/{id}/payment-proof", async (
            string id,
            HttpRequest request,
            MongoDbContext db,
            IWebHostEnvironment environment) =>
        {
            if (!ObjectId.TryParse(id, out _))
            {
                return Results.BadRequest(new { message = "Invalid order ID." });
            }

            if (!request.HasFormContentType)
            {
                return Results.BadRequest(new
                {
                    message = "Send the payment reference and, optionally, a screenshot."
                });
            }

            var form = await request.ReadFormAsync();

            string buyerId = form["buyerId"].ToString().Trim();
            string reference = form["reference"].ToString().Trim();
            var file = form.Files.GetFile("file");

            if (!ObjectId.TryParse(buyerId, out _))
            {
                return Results.BadRequest(new { message = "Invalid buyer ID." });
            }

            if (reference.Length < 4)
            {
                return Results.BadRequest(new
                {
                    message = "Enter the GCash reference number from your receipt."
                });
            }

            var order = await db.Orders
                .Find(o => o.Id == id && o.BuyerId == buyerId)
                .FirstOrDefaultAsync();

            if (order == null)
            {
                return Results.NotFound(new { message = "Order not found." });
            }

            if (string.Equals(
                order.PaymentMethod, "Cash on Delivery",
                StringComparison.OrdinalIgnoreCase))
            {
                return Results.BadRequest(new
                {
                    message = "This order is paid in cash on delivery. No proof is needed."
                });
            }

            if (string.Equals(
                order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
            {
                return Results.BadRequest(new
                {
                    message = "This order is already paid."
                });
            }

            if (string.IsNullOrWhiteSpace(order.PayeeGCashNumber))
            {
                return Results.BadRequest(new
                {
                    message = "This store has not added a GCash number yet. Ask the seller to add it in their profile."
                });
            }

            string? proofUrl = order.PaymentProofUrl;

            // Screenshot is optional, but kept when supplied.
            if (file != null && file.Length > 0)
            {
                const long maxFileSize = 5 * 1024 * 1024;

                if (file.Length > maxFileSize)
                {
                    return Results.BadRequest(new
                    {
                        message = "The screenshot must not be larger than 5 MB."
                    });
                }

                string extension = Path.GetExtension(file.FileName).ToLowerInvariant();

                string[] allowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

                if (!allowedExtensions.Contains(extension))
                {
                    return Results.BadRequest(new
                    {
                        message = "Only JPG, PNG and WEBP screenshots are allowed."
                    });
                }

                string uploadsFolder = Path.Combine(
                    environment.WebRootPath ?? Path.Combine(
                        environment.ContentRootPath, "wwwroot"),
                    "payment-proofs");

                Directory.CreateDirectory(uploadsFolder);

                string fileName = $"{id}_{Guid.NewGuid():N}{extension}";
                string filePath = Path.Combine(uploadsFolder, fileName);

                await using (var stream = new FileStream(
                    filePath, FileMode.Create, FileAccess.Write))
                {
                    await file.CopyToAsync(stream);
                }

                proofUrl = $"/payment-proofs/{fileName}";

                // Remove the previous screenshot so resubmissions do not pile up.
                if (!string.IsNullOrWhiteSpace(order.PaymentProofUrl))
                {
                    string oldPath = Path.Combine(
                        uploadsFolder,
                        Path.GetFileName(order.PaymentProofUrl));

                    if (File.Exists(oldPath))
                    {
                        File.Delete(oldPath);
                    }
                }
            }

            await db.Orders.UpdateOneAsync(
                o => o.Id == id && o.BuyerId == buyerId,
                Builders<Order>.Update
                    .Set(o => o.PaymentStatus, "AwaitingVerification")
                    .Set(o => o.PaymentReference, reference)
                    .Set(o => o.PaymentProofUrl, proofUrl)
                    .Set(o => o.PaymentSubmittedAt, DateTime.UtcNow)
                    .Set(o => o.PaymentVerifiedAt, (DateTime?)null)
                    .Set(o => o.PaymentRejectionNote, (string?)null)
                    .Set(o => o.UpdatedAt, DateTime.UtcNow));

            return Results.Ok(new
            {
                message = "Payment submitted. The seller will verify it shortly.",
                paymentStatus = "AwaitingVerification"
            });
        })
        .DisableAntiforgery();

        // ==========================================
        // SELLER: APPROVE / REJECT / MARK CASH RECEIVED
        // ==========================================

        app.MapPut("/api/orders/{id}/payment", async (
            string id,
            PaymentReviewRequest request,
            MongoDbContext db) =>
        {
            if (!ObjectId.TryParse(id, out _) ||
                !ObjectId.TryParse(request.SellerId, out _))
            {
                return Results.BadRequest(new
                {
                    message = "Invalid order ID or seller ID."
                });
            }

            string status = request.Status?.Trim() ?? string.Empty;

            string[] allowedStatuses = { "Paid", "Rejected", "Unpaid" };

            if (!allowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
            {
                return Results.BadRequest(new
                {
                    message = "Payment status must be Paid, Rejected or Unpaid."
                });
            }

            var order = await db.Orders
                .Find(o => o.Id == id && o.SellerId == request.SellerId)
                .FirstOrDefaultAsync();

            if (order == null)
            {
                return Results.NotFound(new
                {
                    message = "Order not found or does not belong to this seller."
                });
            }

            bool isCash = string.Equals(
                order.PaymentMethod,
                "Cash on Delivery",
                StringComparison.OrdinalIgnoreCase);

            bool isAwaiting = string.Equals(
                order.PaymentStatus, "AwaitingVerification",
                StringComparison.OrdinalIgnoreCase);

            if (string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase) &&
                !isCash &&
                !isAwaiting &&
                !string.Equals(order.PaymentStatus, "Rejected", StringComparison.OrdinalIgnoreCase))
            {
                return Results.BadRequest(new
                {
                    message = "The buyer has not submitted a GCash payment yet."
                });
            }

            if (string.Equals(status, "Rejected", StringComparison.OrdinalIgnoreCase) &&
                !isAwaiting)
            {
                return Results.BadRequest(new
                {
                    message = "Only a submitted GCash payment can be rejected."
                });
            }

            var update = Builders<Order>.Update
                .Set(o => o.PaymentStatus, status)
                .Set(o => o.UpdatedAt, DateTime.UtcNow);

            if (string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase))
            {
                update = update
                    .Set(o => o.PaymentVerifiedAt, DateTime.UtcNow)
                    .Set(o => o.PaymentRejectionNote, (string?)null);
            }
            else if (string.Equals(status, "Rejected", StringComparison.OrdinalIgnoreCase))
            {
                update = update
                    .Set(o => o.PaymentVerifiedAt, (DateTime?)null)
                    .Set(o => o.PaymentRejectionNote,
                        string.IsNullOrWhiteSpace(request.Note)
                            ? "The seller could not match that GCash reference."
                            : request.Note!.Trim());
            }

            await db.Orders.UpdateOneAsync(
                o => o.Id == id && o.SellerId == request.SellerId,
                update);

            return Results.Ok(new
            {
                message = status switch
                {
                    "Paid" => "Payment recorded.",
                    "Rejected" => "Payment rejected. The buyer can send a new proof.",
                    _ => "Payment reset to unpaid."
                },
                paymentStatus = status
            });
        });
    }
}

public record PaymentReviewRequest(
    string SellerId,
    string? Status,
    string? Note
);
