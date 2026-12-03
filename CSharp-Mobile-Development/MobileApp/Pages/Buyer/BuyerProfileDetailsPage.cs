
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Maui.Controls.Shapes;
using MobileApp.Controls;

namespace MobileApp.Pages.Buyer;

/// <summary>
/// Buyer account details: view and edit the name / mobile number, and change the
/// profile picture. Reached by tapping the identity card on the Profile tab.
/// </summary>
public class BuyerProfileDetailsPage : ContentPage
{
    private readonly Label avatarInitials;
    private readonly Border avatarBorder;
    private readonly Entry nameEntry;
    private readonly Entry phoneEntry;
    private readonly Label emailLabel;
    private readonly Button saveButton;
    private readonly Button photoButton;
    private readonly Label statusLabel;
    private readonly ActivityIndicator spinner;

    private bool isBusy;

    public BuyerProfileDetailsPage()
    {
        Title = "Profile details";
        Shell.SetNavBarIsVisible(this, false);
        BackgroundColor = Theme.Canvas;

        avatarInitials = new Label
        {
            Text = BuyerSession.Initials,
            FontSize = 30,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Accent,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        };

        avatarBorder = new Border
        {
            BackgroundColor = Theme.AccentSoft,
            StrokeThickness = 0,
            HeightRequest = 92,
            WidthRequest = 92,
            HorizontalOptions = LayoutOptions.Center,
            StrokeShape = new RoundRectangle { CornerRadius = 46 },
            Content = avatarInitials
        };

        photoButton = new Button
        {
            Text = "Change photo",
            Style = (Style)Application.Current!.Resources["GhostButton"],
            HorizontalOptions = LayoutOptions.Center,
            HeightRequest = 42,
            FontSize = 13
        };
        photoButton.Clicked += OnChangePhotoClicked;

        nameEntry = new Entry
        {
            Placeholder = "Your full name",
            PlaceholderColor = Theme.InkMuted,
            TextColor = Theme.Ink,
            FontSize = 15,
            BackgroundColor = Colors.Transparent
        };

        phoneEntry = new Entry
        {
            Placeholder = "09XX XXX XXXX",
            PlaceholderColor = Theme.InkMuted,
            TextColor = Theme.Ink,
            FontSize = 15,
            Keyboard = Keyboard.Telephone,
            BackgroundColor = Colors.Transparent
        };

        emailLabel = new Label
        {
            Text = BuyerSession.Email,
            FontSize = 14,
            TextColor = Theme.InkSoft,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1
        };

        statusLabel = new Label
        {
            IsVisible = false,
            FontSize = 12.5,
            TextColor = Theme.Success
        };

        spinner = new ActivityIndicator
        {
            IsVisible = false,
            IsRunning = false,
            Color = Theme.Accent,
            HorizontalOptions = LayoutOptions.Center
        };

        saveButton = new Button
        {
            Text = "Save changes",
            Style = (Style)Application.Current!.Resources["AccentButton"]
        };
        saveButton.Clicked += OnSaveClicked;

        var detailsCard = new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(16),
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            Content = new VerticalStackLayout
            {
                Spacing = 16,
                Children =
                {
                    LabelledField("FULL NAME", nameEntry),
                    BuyerChrome.Hairline(),
                    LabelledField("MOBILE NUMBER", phoneEntry),
                    BuyerChrome.Hairline(),
                    new VerticalStackLayout
                    {
                        Spacing = 4,
                        Children =
                        {
                            BuyerChrome.Micro("EMAIL", Theme.InkMuted),
                            emailLabel
                        }
                    }
                }
            }
        };

        var scroll = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(18, 4, 18, 24),
                Spacing = 16,
                Children =
                {
                    new VerticalStackLayout
                    {
                        Spacing = 10,
                        Children = { avatarBorder, photoButton }
                    },
                    BuyerChrome.Micro("ACCOUNT DETAILS"),
                    detailsCard,
                    statusLabel,
                    spinner
                }
            }
        };

        var footer = new VerticalStackLayout
        {
            BackgroundColor = Theme.Surface,
            Padding = new Thickness(18, 12, 18, 18),
            Children = { saveButton }
        };

        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        root.Add(BuyerChrome.TopBar("Profile details"), 0, 0);
        root.Add(scroll, 0, 1);
        root.Add(footer, 0, 2);

        Content = root;
    }

    // ---------- Layout helpers ----------

    private static View LabelledField(string label, View input)
    {
        return new VerticalStackLayout
        {
            Spacing = 2,
            Children =
            {
                BuyerChrome.Micro(label, Theme.InkMuted),
                input
            }
        };
    }

    // ---------- Data ----------

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        UpdateAvatar();
        await LoadProfileAsync();
    }

    private async Task LoadProfileAsync()
    {
        if (string.IsNullOrWhiteSpace(BuyerSession.BuyerId))
        {
            return;
        }

        try
        {
            using var response = await BuyerSession.Api.GetAsync(
                $"api/buyers/{BuyerSession.BuyerId}/profile");

            if (response.IsSuccessStatusCode)
            {
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var root = document.RootElement;

                string name = root.TryGetProperty("fullName", out var nameElement)
                    ? nameElement.GetString() ?? BuyerSession.FullName
                    : BuyerSession.FullName;

                string phone = root.TryGetProperty("phone", out var phoneElement)
                    ? phoneElement.GetString() ?? ""
                    : "";

                string email = root.TryGetProperty("email", out var emailElement)
                    ? emailElement.GetString() ?? BuyerSession.Email
                    : BuyerSession.Email;

                string? photo = root.TryGetProperty("profileImageUrl", out var photoElement)
                    ? photoElement.GetString()
                    : BuyerSession.ProfileImageUrl;

                BuyerSession.FullName = name;
                BuyerSession.Phone = phone;
                BuyerSession.Email = email;
                BuyerSession.ProfileImageUrl = photo;

                nameEntry.Text = name;
                phoneEntry.Text = phone;
                emailLabel.Text = email;

                UpdateAvatar();
            }
        }
        catch (Exception)
        {
            // Offline: fall back to whatever the session already knows.
            nameEntry.Text = string.IsNullOrWhiteSpace(nameEntry.Text)
                ? BuyerSession.FullName
                : nameEntry.Text;

            phoneEntry.Text = string.IsNullOrWhiteSpace(phoneEntry.Text)
                ? BuyerSession.Phone
                : phoneEntry.Text;

            emailLabel.Text = BuyerSession.Email;
        }
    }

    private void UpdateAvatar()
    {
        avatarInitials.Text = BuyerSession.Initials;

        string? photo = BuyerSession.AbsoluteUrl(BuyerSession.ProfileImageUrl);

        if (photo != null && Uri.TryCreate(photo, UriKind.Absolute, out var photoUri))
        {
            avatarBorder.Content = new Image
            {
                Source = ImageSource.FromUri(photoUri),
                Aspect = Aspect.AspectFill
            };
        }
        else
        {
            avatarBorder.Content = avatarInitials;
        }
    }

    // ---------- Save details ----------

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (isBusy)
        {
            return;
        }

        string name = (nameEntry.Text ?? "").Trim();
        string phone = (phoneEntry.Text ?? "").Trim();

        if (name.Length == 0 || phone.Length == 0)
        {
            ShowStatus("Please provide your name and mobile number.", Theme.Danger);
            return;
        }

        try
        {
            SetBusy(true);

            using var response = await BuyerSession.Api.PutAsJsonAsync(
                $"api/buyers/{BuyerSession.BuyerId}/profile",
                new { FullName = name, Phone = phone });

            if (!response.IsSuccessStatusCode)
            {
                ShowStatus("The changes could not be saved. Please try again.", Theme.Danger);
                return;
            }

            BuyerSession.FullName = name;
            BuyerSession.Phone = phone;
            UpdateAvatar();

            ShowStatus("Profile updated.", Theme.Success);
        }
        catch (HttpRequestException)
        {
            ShowStatus("Cannot reach the FishGo server. Check that the API is running.", Theme.Danger);
        }
        catch (TaskCanceledException)
        {
            ShowStatus("The server took too long to respond.", Theme.Danger);
        }
        catch (Exception ex)
        {
            ShowStatus(ex.Message, Theme.Danger);
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ---------- Change profile picture ----------

    private async void OnChangePhotoClicked(object? sender, EventArgs e)
    {
        if (isBusy)
        {
            return;
        }

        try
        {
            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Choose a profile photo",
                FileTypes = FilePickerFileType.Images
            });

            if (result == null)
            {
                return;
            }

            // Fully qualified: the Shapes using above also brings in a Path type.
            string extension = System.IO.Path.GetExtension(result.FileName).ToLowerInvariant();

            if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp"))
            {
                ShowStatus("Please choose a JPG, PNG or WEBP image.", Theme.Danger);
                return;
            }

            SetBusy(true);

            using var stream = await result.OpenReadAsync();
            using var fileContent = new StreamContent(stream);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(
                extension == ".png" ? "image/png"
                : extension == ".webp" ? "image/webp"
                : "image/jpeg");

            using var form = new MultipartFormDataContent
            {
                { fileContent, "file", result.FileName }
            };

            using var response = await BuyerSession.Api.PostAsync(
                $"api/buyers/{BuyerSession.BuyerId}/profile/image",
                form);

            if (!response.IsSuccessStatusCode)
            {
                ShowStatus("The photo could not be uploaded. Please try again.", Theme.Danger);
                return;
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

            if (document.RootElement.TryGetProperty("profileImageUrl", out var urlElement))
            {
                BuyerSession.ProfileImageUrl = urlElement.GetString();
            }

            UpdateAvatar();
            ShowStatus("Profile picture updated.", Theme.Success);
        }
        catch (HttpRequestException)
        {
            ShowStatus("Cannot reach the FishGo server. Check that the API is running.", Theme.Danger);
        }
        catch (Exception ex)
        {
            ShowStatus(ex.Message, Theme.Danger);
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ---------- Small helpers ----------

    private void SetBusy(bool busy)
    {
        isBusy = busy;
        spinner.IsVisible = busy;
        spinner.IsRunning = busy;
        saveButton.IsEnabled = !busy;
        photoButton.IsEnabled = !busy;
        saveButton.Text = busy ? "Saving…" : "Save changes";
    }

    private void ShowStatus(string message, Color color)
    {
        statusLabel.Text = message;
        statusLabel.TextColor = color;
        statusLabel.IsVisible = true;
    }
}
