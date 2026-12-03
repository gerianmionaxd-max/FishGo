
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;

namespace MobileApp.Pages.Seller;

public partial class SellerProfilePage : ContentPage, IQueryAttributable
{
    private static readonly HttpClient httpClient = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    private string SellerId = string.Empty;
    private readonly SellerBottomNavigation bottomNavigation = new("Profile");
    private bool isLoading;

    private SellerProfileResponse? originalProfile;

    private byte[]? selectedImageBytes;
    private string selectedImageExtension = ".jpg";

    public SellerProfilePage()
    {
        InitializeComponent();
        BottomNavigationHost.Content = bottomNavigation;
    }

    // ==========================================
    // RECEIVE SELLER ID
    // ==========================================

    public void ApplyQueryAttributes(
        IDictionary<string, object> query)
    {
        if (query.TryGetValue("SellerId", out var sellerId))
        {
            SellerId = sellerId?.ToString() ?? string.Empty;
            bottomNavigation.SellerId = SellerId;
        }

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await LoadProfileAsync();
        });
    }

    // ==========================================
    // LOAD SELLER PROFILE
    // ==========================================

    private async Task LoadProfileAsync()
    {
        if (isLoading)
            return;

        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await DisplayAlertAsync(
                "Missing Information",
                "Seller information is missing. Please log in again.",
                "OK");

            return;
        }

        try
        {
            isLoading = true;

            var response = await httpClient.GetAsync(
                $"api/sellers/{SellerId}/profile");

            if (!response.IsSuccessStatusCode)
            {
                await DisplayAlertAsync(
                    "Profile Error",
                    "Unable to retrieve your seller profile.",
                    "OK");

                return;
            }

            originalProfile = await response.Content
                .ReadFromJsonAsync<SellerProfileResponse>();

            if (originalProfile == null)
                return;

            DisplayProfile(originalProfile);
            SetEditingMode(false);
        }
        catch (HttpRequestException)
        {
            await DisplayAlertAsync(
                "Connection Error",
                "Cannot connect to FishGo API. Make sure the server is running.",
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
            isLoading = false;
        }
    }

    // ==========================================
    // DISPLAY PROFILE
    // ==========================================

    private void DisplayProfile(SellerProfileResponse profile)
    {
        FullNameEntry.Text = profile.FullName;
        BusinessNameEntry.Text = profile.BusinessName;
        EmailEntry.Text = profile.Email;
        PhoneEntry.Text = profile.Phone;
        GCashNumberEntry.Text = profile.GCashNumber ?? string.Empty;
        GCashNameEntry.Text = profile.GCashName ?? string.Empty;

        ProfileNameLabel.Text = profile.FullName;
        ProfileBusinessLabel.Text = profile.BusinessName;

        AccountStatusLabel.Text =
            string.IsNullOrWhiteSpace(profile.Status)
                ? "SELLER ACCOUNT"
                : profile.Status.ToUpperInvariant();

        CreatedAtLabel.Text = profile.CreatedAt == default
            ? "Not available"
            : profile.CreatedAt.ToLocalTime()
                .ToString("MMMM dd, yyyy");

        ProfileInitialsLabel.Text = GetInitials(profile.FullName);

        DisplayProfileImage(profile.ProfileImageUrl);
    }

    // ==========================================
    // DISPLAY PROFILE IMAGE
    // ==========================================

    private void DisplayProfileImage(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            ProfileImage.Source = null;
            ProfileImage.IsVisible = false;
            ProfileInitialsLabel.IsVisible = true;
            return;
        }

        try
        {
            string fullUrl = imageUrl.StartsWith(
                "http",
                StringComparison.OrdinalIgnoreCase)
                ? imageUrl
                : new Uri(
                    httpClient.BaseAddress!,
                    imageUrl.TrimStart('/')).ToString();

            // Cache-busting ensures a newly uploaded picture appears.
            fullUrl += (fullUrl.Contains('?') ? "&" : "?")
                       + "v=" + DateTime.UtcNow.Ticks;

            ProfileImage.Source = ImageSource.FromUri(
                new Uri(fullUrl));

            ProfileImage.IsVisible = true;
            ProfileInitialsLabel.IsVisible = false;
        }
        catch
        {
            ProfileImage.IsVisible = false;
            ProfileInitialsLabel.IsVisible = true;
        }
    }

    private string GetInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "S";

        var parts = fullName.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 1)
            return parts[0][0].ToString().ToUpperInvariant();

        return string.Concat(
            parts[0][0],
            parts[^1][0]).ToUpperInvariant();
    }

    // ==========================================
    // TAKE PHOTO USING CAMERA
    // ==========================================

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
                    "Camera capture is not supported on this device.",
                    "OK");

                return;
            }

            var photo = await MediaPicker.Default.CapturePhotoAsync();

            if (photo == null)
                return;

            await LoadSelectedImageAsync(photo);
        }
        catch (PermissionException)
        {
            await DisplayAlertAsync(
                "Permission Required",
                "Please allow FishGo to access your camera.",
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

    // ==========================================
    // CHOOSE PHOTO FROM GALLERY
    // ==========================================

    private async void OnChoosePhotoClicked(
        object? sender,
        EventArgs e)
    {
        try
        {
            var photo = await FilePicker.Default.PickAsync(
                new PickOptions
                {
                    PickerTitle = "Select your profile picture",
                    FileTypes = FilePickerFileType.Images
                });

            if (photo == null)
                return;

            await LoadSelectedImageAsync(photo);
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Gallery Error",
                ex.Message,
                "OK");
        }
    }

    // ==========================================
    // LOAD AND PREVIEW SELECTED IMAGE
    // ==========================================

    private async Task LoadSelectedImageAsync(FileResult photo)
    {
        string extension = Path.GetExtension(photo.FileName)
            .ToLowerInvariant();

        string[] allowedExtensions =
        {
            ".jpg", ".jpeg", ".png", ".webp"
        };

        if (!allowedExtensions.Contains(extension))
        {
            await DisplayAlertAsync(
                "Invalid Image",
                "Please select a JPG, JPEG, PNG, or WEBP image.",
                "OK");

            return;
        }

        await using var stream = await photo.OpenReadAsync();
        using var memoryStream = new MemoryStream();

        await stream.CopyToAsync(memoryStream);

        if (memoryStream.Length > 5 * 1024 * 1024)
        {
            await DisplayAlertAsync(
                "Image Too Large",
                "Please select an image smaller than 5 MB.",
                "OK");

            return;
        }

        if (memoryStream.Length == 0)
        {
            await DisplayAlertAsync(
                "Invalid Image",
                "The selected image is empty.",
                "OK");

            return;
        }

        selectedImageBytes = memoryStream.ToArray();
        selectedImageExtension = extension;

        ProfileImage.Source = ImageSource.FromStream(
            () => new MemoryStream(selectedImageBytes));

        ProfileImage.IsVisible = true;
        ProfileInitialsLabel.IsVisible = false;

        UploadProfilePhotoButton.IsVisible = true;
    }

    // ==========================================
    // UPLOAD PROFILE IMAGE
    // ==========================================

    private async void OnUploadProfilePhotoClicked(
        object? sender,
        EventArgs e)
    {
        if (selectedImageBytes == null)
            return;

        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await DisplayAlertAsync(
                "Error",
                "Seller ID is missing.",
                "OK");

            return;
        }

        try
        {
            UploadProfilePhotoButton.IsEnabled = false;
            UploadProfilePhotoButton.Text = "Uploading...";

            using var form = new MultipartFormDataContent();

            var imageContent = new ByteArrayContent(
                selectedImageBytes);

            imageContent.Headers.ContentType =
                new MediaTypeHeaderValue(
                    GetContentType(selectedImageExtension));

            form.Add(
                imageContent,
                "file",
                $"profile{selectedImageExtension}");

            var response = await httpClient.PostAsync(
                $"api/sellers/{SellerId}/profile/image",
                form);

            string responseText =
                await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                await DisplayAlertAsync(
                    "Upload Failed",
                    $"Unable to upload your picture. {responseText}",
                    "OK");

                return;
            }

            selectedImageBytes = null;
            UploadProfilePhotoButton.IsVisible = false;

            await DisplayAlertAsync(
                "Success",
                "Your profile picture has been uploaded successfully.",
                "OK");

            await LoadProfileAsync();
        }
        catch (HttpRequestException)
        {
            await DisplayAlertAsync(
                "Connection Error",
                "Cannot connect to FishGo API.",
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
            UploadProfilePhotoButton.IsEnabled = true;
            UploadProfilePhotoButton.Text = "Upload Profile Picture";
        }
    }

    private string GetContentType(string extension)
    {
        return extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
    }

    // ==========================================
    // EDIT PROFILE
    // ==========================================

    private void OnEditProfileClicked(
        object? sender,
        EventArgs e)
    {
        SetEditingMode(true);
    }

    private void SetEditingMode(bool editing)
    {
        FullNameEntry.IsReadOnly = !editing;
        BusinessNameEntry.IsReadOnly = !editing;
        EmailEntry.IsReadOnly = !editing;
        PhoneEntry.IsReadOnly = !editing;
        GCashNumberEntry.IsReadOnly = !editing;
        GCashNameEntry.IsReadOnly = !editing;

        EditProfileButton.IsVisible = !editing;
        SaveChangesButton.IsVisible = editing;
        CancelEditButton.IsVisible = editing;

        Color entryColor = editing
            ? Color.FromArgb("#FFFFFF")
            : Color.FromArgb("#F5F9FA");

        FullNameEntry.BackgroundColor = entryColor;
        BusinessNameEntry.BackgroundColor = entryColor;
        EmailEntry.BackgroundColor = entryColor;
        PhoneEntry.BackgroundColor = entryColor;
        GCashNumberEntry.BackgroundColor = entryColor;
        GCashNameEntry.BackgroundColor = entryColor;
    }

    // ==========================================
    // CANCEL EDITING
    // ==========================================

    private async void OnCancelEditClicked(
        object? sender,
        EventArgs e)
    {
        if (originalProfile != null)
            DisplayProfile(originalProfile);

        SetEditingMode(false);

        await Task.CompletedTask;
    }

    // ==========================================
    // SAVE PROFILE CHANGES
    // ==========================================

    private async void OnSaveChangesClicked(
        object? sender,
        EventArgs e)
    {
        string fullName = FullNameEntry.Text?.Trim() ?? "";
        string businessName = BusinessNameEntry.Text?.Trim() ?? "";
        string email = EmailEntry.Text?.Trim() ?? "";
        string phone = PhoneEntry.Text?.Trim() ?? "";
        string gcashNumber = GCashNumberEntry.Text?.Trim() ?? "";
        string gcashName = GCashNameEntry.Text?.Trim() ?? "";

        if (gcashNumber.Length > 0 && gcashName.Length == 0)
        {
            await DisplayAlertAsync(
                "GCash Account Name Missing",
                "Add the account name that goes with the GCash number, so buyers can check who they are paying.",
                "OK");

            return;
        }

        if (string.IsNullOrWhiteSpace(fullName) ||
            string.IsNullOrWhiteSpace(businessName) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(phone))
        {
            await DisplayAlertAsync(
                "Incomplete Information",
                "Please complete all profile fields.",
                "OK");

            return;
        }

        if (!email.Contains('@') || !email.Contains('.'))
        {
            await DisplayAlertAsync(
                "Invalid Email",
                "Please enter a valid email address.",
                "OK");

            return;
        }

        bool confirm = await DisplayAlertAsync(
            "Save Changes",
            "Are you sure you want to update your seller profile?",
            "Save",
            "Cancel");

        if (!confirm)
            return;

        await UpdateProfileAsync(
            fullName,
            businessName,
            email,
            phone,
            gcashNumber,
            gcashName);
    }

    private async Task UpdateProfileAsync(
        string fullName,
        string businessName,
        string email,
        string phone,
        string gcashNumber,
        string gcashName)
    {
        try
        {
            SaveChangesButton.IsEnabled = false;

            var request = new SellerProfileUpdateRequest
            {
                FullName = fullName,
                BusinessName = businessName,
                Email = email,
                Phone = phone,
                GCashNumber = gcashNumber,
                GCashName = gcashName
            };

            var response = await httpClient.PutAsJsonAsync(
                $"api/sellers/{SellerId}/profile",
                request);

            if (!response.IsSuccessStatusCode)
            {
                string responseText =
                    await response.Content.ReadAsStringAsync();

                string message =
                    $"Unable to update your profile. ({(int)response.StatusCode})";

                try
                {
                    using var document = JsonDocument.Parse(responseText);

                    if (document.RootElement.TryGetProperty(
                        "message",
                        out var messageElement))
                    {
                        message = messageElement.GetString() ?? message;
                    }
                }
                catch
                {
                    // Use default error message.
                }

                await DisplayAlertAsync(
                    "Update Failed",
                    message,
                    "OK");

                return;
            }

            var updatedProfile = await response.Content
                .ReadFromJsonAsync<SellerProfileResponse>();

            if (updatedProfile == null)
                return;

            originalProfile = updatedProfile;

            DisplayProfile(updatedProfile);
            SetEditingMode(false);

            await DisplayAlertAsync(
                "Success",
                "Your seller profile has been updated successfully.",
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
            SaveChangesButton.IsEnabled = true;
        }
    }

    // ==========================================
    // LOG OUT
    // ==========================================

    private async void OnLogoutClicked(
        object? sender,
        EventArgs e)
    {
        bool confirm = await DisplayAlertAsync(
            "Log Out",
            "Are you sure you want to log out of your seller account?",
            "Log Out",
            "Cancel");

        if (!confirm)
            return;

        var window = Application.Current?.Windows.FirstOrDefault();

        if (window != null)
            window.Page = new AppShell();
    }
}

// ==========================================
// PROFILE RESPONSE MODEL
// ==========================================

public class SellerProfileResponse
{
    public string Id { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string BusinessName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public string? ProfileImageUrl { get; set; }

    public string? GCashNumber { get; set; }

    public string? GCashName { get; set; }
}

// ==========================================
// PROFILE UPDATE REQUEST
// ==========================================

public class SellerProfileUpdateRequest
{
    public string FullName { get; set; } = string.Empty;

    public string BusinessName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string? GCashNumber { get; set; }

    public string? GCashName { get; set; }
}
