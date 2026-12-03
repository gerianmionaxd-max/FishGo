
using System.Net.Http.Json;

namespace MobileApp.Pages.Seller;

public partial class SellerOrderDetailsPage : ContentPage, IQueryAttributable
{
    private static readonly HttpClient httpClient = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(60)
    };

    private string SellerId = string.Empty;
    private string OrderId = string.Empty;

    private byte[]? selectedPhotoBytes;
    private string selectedPhotoFileName = string.Empty;
    private string selectedPhotoContentType = "image/jpeg";

    private bool isUpdating;

    public SellerOrderDetailsPage()
    {
        InitializeComponent();
    }

    // RECEIVE SELLER AND ORDER IDs
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("SellerId", out var sellerId))
            SellerId = sellerId?.ToString() ?? string.Empty;

        if (query.TryGetValue("OrderId", out var orderId))
            OrderId = orderId?.ToString() ?? string.Empty;

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await LoadOrderDetailsAsync();
        });
    }

    // LOAD ORDER DETAILS
    private async Task LoadOrderDetailsAsync()
    {
        if (string.IsNullOrWhiteSpace(SellerId) ||
            string.IsNullOrWhiteSpace(OrderId))
        {
            await DisplayAlertAsync(
                "Missing Information",
                "Order or seller information is missing.",
                "OK");

            return;
        }

        try
        {
            LoadingIndicator.IsVisible = true;
            LoadingIndicator.IsRunning = true;

            var response = await httpClient.GetAsync(
                $"api/orders/{OrderId}/{SellerId}");

            if (!response.IsSuccessStatusCode)
            {
                await DisplayAlertAsync(
                    "Error",
                    "Unable to retrieve order details.",
                    "OK");

                return;
            }

            var order = await response.Content
                .ReadFromJsonAsync<OrderDetailsResponse>();

            if (order == null)
            {
                await DisplayAlertAsync(
                    "Error",
                    "The server returned no order information.",
                    "OK");

                return;
            }

            DisplayOrder(order);
        }
        catch (TaskCanceledException)
        {
            await DisplayAlertAsync(
                "Timeout",
                "The server took too long to respond.",
                "OK");
        }
        catch (HttpRequestException)
        {
            await DisplayAlertAsync(
                "Connection Error",
                "Cannot connect to FishGo API. Check if the API server is running.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Error",
                ex.Message,
                "OK");
        }
        finally
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
        }
    }

    // DISPLAY ORDER INFORMATION
    private void DisplayOrder(OrderDetailsResponse order)
    {
        OrderNumberLabel.Text =
            $"Order #{ShortId(order.Id)}";

        OrderDateLabel.Text =
            order.CreatedAt.ToLocalTime()
                .ToString("MMMM dd, yyyy - hh:mm tt");

        string status = order.Status ?? "Pending";

        StatusLabel.Text = status;

        UpdateStatusAppearance(status);
        UpdateOrderActions(status);

        DeliveryAddressLabel.Text =
            string.IsNullOrWhiteSpace(order.DeliveryAddress)
                ? "Not available"
                : order.DeliveryAddress;

        BarangayLabel.Text =
            order.Barangay ?? "Not specified";

        PaymentMethodLabel.Text =
            order.PaymentMethod ?? "Not specified";

        PaymentStatusLabel.Text =
            order.PaymentStatus ?? "Pending";

        SubtotalLabel.Text = $"₱{order.Subtotal:N2}";
        DeliveryFeeLabel.Text = $"₱{order.DeliveryFee:N2}";
        TotalAmountLabel.Text = $"₱{order.TotalAmount:N2}";

        var items = order.Items ?? new List<OrderDetailsItem>();

        OrderItemsCollectionView.ItemsSource = items.Select(item =>
            new OrderDetailsItemDisplay
            {
                ProductName = item.ProductName,
                QuantityText = $"{item.QuantityKg:0.##} kg",
                PriceText = $"₱{item.PricePerKg:N2} / kg",
                SubtotalText = $"₱{item.Subtotal:N2}"
            }).ToList();

        CompletionProofCard.IsVisible =
            order.ProofSubmitted &&
            !string.IsNullOrWhiteSpace(order.CompletionImageUrl);

        if (CompletionProofCard.IsVisible)
        {
            SellerMessageLabel.Text =
                order.SellerMessage ?? string.Empty;

            CompletionImage.Source =
                order.CompletionImageUrl;

            ProofDateLabel.Text = order.ProofSubmittedAt.HasValue
                ? $"Submitted: {order.ProofSubmittedAt.Value.ToLocalTime():MMM dd, yyyy - hh:mm tt}"
                : "Proof submitted";
        }
    }

    // SHOW ACTIONS BASED ON ORDER STATUS
    private void UpdateOrderActions(string status)
    {
        // Pending used to hide the whole card, which left the seller with no way
        // to accept or reject an order at all.
        bool isPending = status.Equals(
            "Pending",
            StringComparison.OrdinalIgnoreCase);

        bool isConfirmed = status.Equals(
            "Confirmed",
            StringComparison.OrdinalIgnoreCase);

        bool isPreparing = status.Equals(
            "Preparing",
            StringComparison.OrdinalIgnoreCase);

        bool isReady = status.Equals(
            "ReadyForDelivery",
            StringComparison.OrdinalIgnoreCase);

        OrderActionsCard.IsVisible =
            isPending || isConfirmed || isPreparing || isReady;

        PendingDecisionLayout.IsVisible = isPending;

        StartPreparingButton.IsVisible = isConfirmed;

        CompletionUploadLayout.IsVisible = isPreparing;

        CompleteOrderButton.IsVisible = isReady;

        if (isPending)
        {
            OrderActionDescription.Text =
                "A buyer is waiting. Confirm the order to start preparing, or decline it if you cannot fulfil it.";
        }
        else if (isConfirmed)
        {
            OrderActionDescription.Text =
                "The order is confirmed. Start preparing the seafood when ready.";
        }
        else if (isPreparing)
        {
            OrderActionDescription.Text =
                "Prepare, weigh, and pack the seafood. Submit a photo and message when it is ready for delivery.";
        }
        else if (isReady)
        {
            OrderActionDescription.Text =
                "This order is ready for delivery. Mark it as completed after delivery.";
        }
    }

    // UPDATE STATUS APPEARANCE
    private void UpdateStatusAppearance(string status)
    {
        var colors = status switch
        {
            "Pending" => ("#FFF3D6", "#A66A00"),
            "Confirmed" => ("#DCEEFF", "#1769AA"),
            "Preparing" => ("#E9E1FF", "#6842A6"),
            "ReadyForDelivery" => ("#D9F5EF", "#087E8B"),
            "Completed" => ("#DDF4E2", "#238443"),
            "Rejected" => ("#FFE0E0", "#B42318"),
            _ => ("#EEEEEE", "#666666")
        };

        StatusBorder.BackgroundColor =
            Color.FromArgb(colors.Item1);

        StatusLabel.TextColor =
            Color.FromArgb(colors.Item2);
    }

    // CONFIRM ORDER
    private async void OnConfirmOrderClicked(
        object? sender,
        EventArgs e)
    {
        bool confirm = await DisplayAlertAsync(
            "Confirm order",
            "Accept this order and let the buyer know you are preparing it?",
            "Confirm",
            "Cancel");

        if (!confirm)
            return;

        await UpdateOrderStatusAsync("Confirmed");
    }

    // DECLINE ORDER
    private async void OnDeclineOrderClicked(
        object? sender,
        EventArgs e)
    {
        bool confirm = await DisplayAlertAsync(
            "Decline order",
            "Decline this order? The buyer will see it as rejected and it cannot be reopened.",
            "Decline",
            "Keep it");

        if (!confirm)
            return;

        await UpdateOrderStatusAsync("Rejected");
    }

    // START PREPARING
    private async void OnStartPreparingClicked(
        object? sender,
        EventArgs e)
    {
        bool confirm = await DisplayAlertAsync(
            "Start Preparing",
            "Are you ready to start preparing this seafood order?",
            "Yes, Start",
            "Cancel");

        if (!confirm)
            return;

        await UpdateOrderStatusAsync("Preparing");
    }

    // TAKE PHOTO USING CAMERA
    private async void OnTakePhotoClicked(
        object? sender,
        EventArgs e)
    {
        try
        {
            if (!MediaPicker.Default.IsCaptureSupported)
            {
                await DisplayAlertAsync(
                    "Camera Unavailable",
                    "Photo capture is not supported on this device.",
                    "OK");

                return;
            }

            var photo = await MediaPicker.Default.CapturePhotoAsync();

            if (photo == null)
                return;

            await LoadSelectedPhotoAsync(photo);
        }
        catch (PermissionException)
        {
            await DisplayAlertAsync(
                "Camera Permission",
                "Please allow FishGo to access the camera in your device settings.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Camera Error",
                ex.Message,
                "OK");
        }
    }

    // SELECT PHOTO FROM GALLERY
    private async void OnChoosePhotoClicked(
        object? sender,
        EventArgs e)
    {
        try
        {
            var photo = await FilePicker.Default.PickAsync(
                new PickOptions
                {
                    PickerTitle = "Select completion photo",
                    FileTypes = FilePickerFileType.Images
                });

            if (photo == null)
                return;

            await LoadSelectedPhotoAsync(photo);
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Photo Selection Error",
                ex.Message,
                "OK");
        }
    }

    // LOAD AND PREVIEW SELECTED PHOTO
    private async Task LoadSelectedPhotoAsync(FileResult photo)
    {
        string extension = Path.GetExtension(photo.FileName)
            .ToLowerInvariant();

        var allowedExtensions = new[]
        {
            ".jpg",
            ".jpeg",
            ".png",
            ".webp"
        };

        if (!allowedExtensions.Contains(extension))
        {
            await DisplayAlertAsync(
                "Invalid Photo",
                "Please select a JPG, JPEG, PNG, or WEBP image.",
                "OK");

            return;
        }

        using var stream = await photo.OpenReadAsync();
        using var memoryStream = new MemoryStream();

        await stream.CopyToAsync(memoryStream);

        if (memoryStream.Length > 5 * 1024 * 1024)
        {
            await DisplayAlertAsync(
                "Photo Too Large",
                "Please choose an image that is 5 MB or smaller.",
                "OK");

            return;
        }

        selectedPhotoBytes = memoryStream.ToArray();
        selectedPhotoFileName = $"completion{extension}";

        selectedPhotoContentType = extension switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };

        SelectedPhotoPreview.Source =
            ImageSource.FromStream(
                () => new MemoryStream(selectedPhotoBytes));

        SelectedPhotoPreview.IsVisible = true;
        SelectedPhotoLabel.Text = photo.FileName;
    }

    // SUBMIT COMPLETION PROOF
    private async void OnSubmitCompletionProofClicked(
        object? sender,
        EventArgs e)
    {
        string message = SellerMessageEditor.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(message))
        {
            await DisplayAlertAsync(
                "Message Required",
                "Please write a completion message for the buyer.",
                "OK");

            return;
        }

        if (selectedPhotoBytes == null ||
            selectedPhotoBytes.Length == 0)
        {
            await DisplayAlertAsync(
                "Photo Required",
                "Please take or select a completion photo.",
                "OK");

            return;
        }

        bool confirm = await DisplayAlertAsync(
            "Submit Completion Proof",
            "Are you sure you want to submit this message and photo? The order will be marked Ready for Delivery.",
            "Submit",
            "Cancel");

        if (!confirm)
            return;

        await UploadCompletionProofAsync(message);
    }

    // UPLOAD PHOTO AND MESSAGE TO API
    private async Task UploadCompletionProofAsync(string message)
    {
        if (isUpdating)
            return;

        try
        {
            isUpdating = true;

            SubmitCompletionProofButton.IsEnabled = false;
            LoadingIndicator.IsVisible = true;
            LoadingIndicator.IsRunning = true;

            using var form = new MultipartFormDataContent();

            form.Add(
                new StringContent(SellerId),
                "sellerId");

            form.Add(
                new StringContent(message),
                "message");

            var imageContent = new ByteArrayContent(selectedPhotoBytes!);

            imageContent.Headers.ContentType =
                new System.Net.Http.Headers.MediaTypeHeaderValue(
                    selectedPhotoContentType);

            form.Add(
                imageContent,
                "file",
                selectedPhotoFileName);

            var response = await httpClient.PostAsync(
                $"api/orders/{OrderId}/completion-proof",
                form);

            if (!response.IsSuccessStatusCode)
            {
                string errorMessage =
                    await response.Content.ReadAsStringAsync();

                await DisplayAlertAsync(
                    "Upload Failed",
                    string.IsNullOrWhiteSpace(errorMessage)
                        ? "Unable to submit completion proof."
                        : errorMessage,
                    "OK");

                return;
            }

            await DisplayAlertAsync(
                "Proof Submitted",
                "Your completion photo and message have been submitted. The order is now Ready for Delivery.",
                "OK");

            SellerMessageEditor.Text = string.Empty;
            selectedPhotoBytes = null;
            selectedPhotoFileName = string.Empty;

            SelectedPhotoPreview.Source = null;
            SelectedPhotoPreview.IsVisible = false;
            SelectedPhotoLabel.Text = "No photo selected";

            await LoadOrderDetailsAsync();
        }
        catch (TaskCanceledException)
        {
            await DisplayAlertAsync(
                "Timeout",
                "The server took too long to upload the photo.",
                "OK");
        }
        catch (HttpRequestException)
        {
            await DisplayAlertAsync(
                "Connection Error",
                "Cannot connect to FishGo API. Check if the API server is running.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Upload Error",
                ex.Message,
                "OK");
        }
        finally
        {
            isUpdating = false;

            SubmitCompletionProofButton.IsEnabled = true;
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
        }
    }

    // MARK ORDER AS COMPLETED
    private async void OnCompleteOrderClicked(
        object? sender,
        EventArgs e)
    {
        bool confirm = await DisplayAlertAsync(
            "Complete Order",
            "Confirm that this order has been delivered to the buyer?",
            "Yes, Complete",
            "Cancel");

        if (!confirm)
            return;

        await UpdateOrderStatusAsync("Completed");
    }

    // UPDATE STATUS THROUGH API
    private async Task UpdateOrderStatusAsync(string newStatus)
    {
        if (isUpdating)
            return;

        try
        {
            isUpdating = true;

            ConfirmOrderButton.IsEnabled = false;
            DeclineOrderButton.IsEnabled = false;
            StartPreparingButton.IsEnabled = false;
            CompleteOrderButton.IsEnabled = false;

            LoadingIndicator.IsVisible = true;
            LoadingIndicator.IsRunning = true;

            var request = new OrderStatusUpdateRequest
            {
                SellerId = SellerId,
                Status = newStatus
            };

            var response = await httpClient.PutAsJsonAsync(
                $"api/orders/{OrderId}/status",
                request);

            if (!response.IsSuccessStatusCode)
            {
                string errorMessage =
                    await response.Content.ReadAsStringAsync();

                await DisplayAlertAsync(
                    "Update Failed",
                    string.IsNullOrWhiteSpace(errorMessage)
                        ? "The server could not update this order."
                        : errorMessage,
                    "OK");

                return;
            }

            string successMessage = newStatus switch
            {
                "Confirmed" =>
                    "The order is confirmed. The buyer can now see that you accepted it.",

                "Rejected" =>
                    "The order is declined. The buyer will see it as rejected.",

                "Preparing" =>
                    "The order is now being prepared.",

                "Completed" =>
                    "The order has been marked as completed.",

                _ =>
                    "The order status has been updated."
            };

            await DisplayAlertAsync(
                "Order Updated",
                successMessage,
                "OK");

            await LoadOrderDetailsAsync();
        }
        catch (TaskCanceledException)
        {
            await DisplayAlertAsync(
                "Timeout",
                "The server took too long to respond.",
                "OK");
        }
        catch (HttpRequestException)
        {
            await DisplayAlertAsync(
                "Connection Error",
                "Cannot connect to FishGo API. Check if the API server is running.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Error",
                ex.Message,
                "OK");
        }
        finally
        {
            isUpdating = false;

            ConfirmOrderButton.IsEnabled = true;
            DeclineOrderButton.IsEnabled = true;
            StartPreparingButton.IsEnabled = true;
            CompleteOrderButton.IsEnabled = true;

            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
        }
    }

    // BACK BUTTON
    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("..");
    }

    // SHORT ORDER ID
    private static string ShortId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return "N/A";

        return id.Length > 8
            ? id[..8].ToUpperInvariant()
            : id.ToUpperInvariant();
    }
}

// ORDER STATUS UPDATE REQUEST
public class OrderStatusUpdateRequest
{
    public string SellerId { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;
}

// ORDER API RESPONSE
public class OrderDetailsResponse
{
    public string? Id { get; set; }

    public string? BuyerId { get; set; }

    public string? SellerId { get; set; }

    public List<OrderDetailsItem>? Items { get; set; }

    public decimal Subtotal { get; set; }

    public decimal DeliveryFee { get; set; }

    public decimal TotalAmount { get; set; }

    public string? DeliveryAddress { get; set; }

    public string? Barangay { get; set; }

    public string? PaymentMethod { get; set; }

    public string? PaymentStatus { get; set; }

    public string? Status { get; set; }

    public string? SellerMessage { get; set; }

    public string? CompletionImageUrl { get; set; }

    public bool ProofSubmitted { get; set; }

    public DateTime? ProofSubmittedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

// ORDER ITEM
public class OrderDetailsItem
{
    public string? ProductId { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public decimal PricePerKg { get; set; }

    public decimal QuantityKg { get; set; }

    public decimal Subtotal { get; set; }
}

// ORDER ITEM DISPLAY MODEL
public class OrderDetailsItemDisplay
{
    public string ProductName { get; set; } = string.Empty;

    public string QuantityText { get; set; } = string.Empty;

    public string PriceText { get; set; } = string.Empty;

    public string SubtotalText { get; set; } = string.Empty;
}
