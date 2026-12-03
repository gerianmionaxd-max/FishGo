
using System.Globalization;
using System.IO;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MobileApp.Pages.Seller;

public partial class EditProductPage : ContentPage, IQueryAttributable
{
    private static readonly HttpClient httpClient = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    private string SellerId = string.Empty;
    private string ProductId = string.Empty;
    private string? currentImageUrl;

    private byte[]? selectedImageBytes;
    private string? selectedImageFileName;

    private readonly string[] categories =
    {
        "Fish",
        "Shrimp & Prawns",
        "Crabs & Lobsters",
        "Squid & Octopus",
        "Shellfish",
        "Processed Seafood",
        "Other"
    };

    public EditProductPage()
    {
        InitializeComponent();
        CategoryPicker.ItemsSource = categories;
    }

    public void ApplyQueryAttributes(
        IDictionary<string, object> query)
    {
        SellerId = query["SellerId"]?.ToString() ?? "";
        ProductId = query["ProductId"]?.ToString() ?? "";

        ProductNameEntry.Text =
            query["ProductName"]?.ToString() ?? "";

        string category = query["Category"]?.ToString() ?? "";
        CategoryPicker.SelectedItem = category;

        DescriptionEditor.Text =
            query["Description"]?.ToString() ?? "";

        PriceEntry.Text = Convert.ToString(
            query["PricePerKg"],
            CultureInfo.InvariantCulture);

        StockEntry.Text = Convert.ToString(
            query["StockKg"],
            CultureInfo.InvariantCulture);

        currentImageUrl = query["ImageUrl"]?.ToString();

        if (!string.IsNullOrWhiteSpace(currentImageUrl))
        {
            ProductImagePreview.Source = currentImageUrl;
        }
    }

    // ==========================================
    // SELECT PRODUCT IMAGE
    // ==========================================

    private async void OnProductImageTapped(
        object? sender, TappedEventArgs e)
    {
        try
        {
            string action = await DisplayActionSheetAsync(
                "Product Image",
                "Cancel",
                null,
                "Take Photo",
                "Choose from Gallery");

            FileResult? photo = null;

            if (action == "Take Photo")
            {
                if (!MediaPicker.Default.IsCaptureSupported)
                {
                    await DisplayAlertAsync(
                        "Unavailable",
                        "Camera capture is not supported on this device.",
                        "OK");
                    return;
                }

                photo = await MediaPicker.Default.CapturePhotoAsync();
            }
            else if (action == "Choose from Gallery")
            {
                // PickPhotosAsync replaces the obsolete PickPhotoAsync and can
                // return several files; a product has a single photo, so the
                // first selection wins.
                List<FileResult> picks =
                    await MediaPicker.Default.PickPhotosAsync();

                photo = picks.FirstOrDefault();
            }

            if (photo == null)
                return;

            using Stream stream = await photo.OpenReadAsync();
            using MemoryStream memory = new();

            await stream.CopyToAsync(memory);

            selectedImageBytes = memory.ToArray();
            selectedImageFileName = photo.FileName;

            ProductImagePreview.Source =
                ImageSource.FromStream(
                    () => new MemoryStream(selectedImageBytes));

            await DisplayAlertAsync(
                "Image Selected",
                "Your product photo is ready for upload.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Image Error",
                ex.Message,
                "OK");
        }
    }

    // ==========================================
    // UPLOAD PRODUCT IMAGE
    // ==========================================

    private async Task<string?> UploadProductImageAsync()
    {
        if (selectedImageBytes == null ||
            selectedImageBytes.Length == 0)
        {
            return currentImageUrl;
        }

        using var form = new MultipartFormDataContent();

        using var imageContent =
            new ByteArrayContent(selectedImageBytes);

        string extension = Path.GetExtension(
            selectedImageFileName ?? "").ToLowerInvariant();

        string contentType = extension switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".jpg" or ".jpeg" => "image/jpeg",
            _ => "application/octet-stream"
        };

        imageContent.Headers.ContentType =
            new MediaTypeHeaderValue(contentType);

        string fileName =
            Path.GetFileName(selectedImageFileName ?? "product.jpg");

        form.Add(imageContent, "file", fileName);

        var response = await httpClient.PostAsync(
            "api/products/upload-image",
            form);

        if (!response.IsSuccessStatusCode)
        {
            string error =
                await response.Content.ReadAsStringAsync();

            throw new Exception(
                $"Image upload failed: {error}");
        }

        var result = await response.Content
            .ReadFromJsonAsync<UploadImageResponse>();

        if (string.IsNullOrWhiteSpace(result?.ImageUrl))
        {
            throw new Exception(
                "The server did not return an image URL.");
        }

        return result.ImageUrl;
    }

    private class UploadImageResponse
    {
        public string? ImageUrl { get; set; }
    }

    // ==========================================
    // CANCEL
    // ==========================================

    private async void OnCancelClicked(
        object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("..");
    }

    // ==========================================
    // SAVE PRODUCT CHANGES
    // ==========================================

    private async void OnSaveChangesClicked(
        object? sender, EventArgs e)
    {
        string productName =
            ProductNameEntry.Text?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(SellerId) ||
            string.IsNullOrWhiteSpace(ProductId))
        {
            await DisplayAlertAsync(
                "Error",
                "Product or seller information is missing.",
                "OK");
            return;
        }

        if (string.IsNullOrWhiteSpace(productName) ||
            CategoryPicker.SelectedIndex == -1 ||
            string.IsNullOrWhiteSpace(PriceEntry.Text) ||
            string.IsNullOrWhiteSpace(StockEntry.Text))
        {
            await DisplayAlertAsync(
                "Missing Information",
                "Please complete all required fields.",
                "OK");
            return;
        }

        if (!decimal.TryParse(
            PriceEntry.Text,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out decimal pricePerKg) || pricePerKg <= 0)
        {
            await DisplayAlertAsync(
                "Invalid Price",
                "Enter a valid price greater than zero.",
                "OK");
            return;
        }

        if (!decimal.TryParse(
            StockEntry.Text,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out decimal stockKg) || stockKg < 0)
        {
            await DisplayAlertAsync(
                "Invalid Stock",
                "Stock cannot be negative.",
                "OK");
            return;
        }

        Button? saveButton = sender as Button;

        try
        {
            if (saveButton != null)
            {
                saveButton.IsEnabled = false;
                saveButton.Text = "Saving...";
            }

            // Upload a newly selected image first.
            string? imageUrl = await UploadProductImageAsync();

            var productData = new
            {
                ProductName = productName,
                Category = CategoryPicker.SelectedItem?.ToString() ?? "",
                Description = DescriptionEditor.Text?.Trim() ?? "",
                PricePerKg = pricePerKg,
                StockKg = stockKg,
                ImageUrl = imageUrl
            };

            var response = await httpClient.PutAsJsonAsync(
                $"api/products/{SellerId}/{ProductId}",
                productData);

            if (response.IsSuccessStatusCode)
            {
                await DisplayAlertAsync(
                    "Success",
                    "Product updated successfully!",
                    "OK");

                await Shell.Current.GoToAsync("..");
            }
            else
            {
                string error =
                    await response.Content.ReadAsStringAsync();

                await DisplayAlertAsync(
                    "Update Failed",
                    error,
                    "OK");
            }
        }
        catch (HttpRequestException)
        {
            await DisplayAlertAsync(
                "Connection Error",
                "Cannot connect to the FishGo API. Check that the server is running.",
                "OK");
        }
        catch (TaskCanceledException)
        {
            await DisplayAlertAsync(
                "Timeout",
                "The server took too long to respond.",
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
            if (saveButton != null)
            {
                saveButton.IsEnabled = true;
                saveButton.Text = "Save Changes";
            }
        }
    }
}
