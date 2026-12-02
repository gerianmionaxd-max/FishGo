using MobileApp.Pages.Seller;
using MobileApp.Pages.Buyer;
namespace MobileApp;
public partial class AppShell : Shell
{
 public AppShell()
 {
  InitializeComponent();
  Routing.RegisterRoute(nameof(SellerRegisterPage),typeof(SellerRegisterPage));
  Routing.RegisterRoute(nameof(SellerDashboardPage),typeof(SellerDashboardPage));
  Routing.RegisterRoute(nameof(ProductListPage),typeof(ProductListPage));
  Routing.RegisterRoute(nameof(AddProductPage),typeof(AddProductPage));
  Routing.RegisterRoute(nameof(EditProductPage),typeof(EditProductPage));
  Routing.RegisterRoute(nameof(SellerOrderPage),typeof(SellerOrderPage));
  Routing.RegisterRoute(nameof(SellerOrderDetailsPage),typeof(SellerOrderDetailsPage));
  Routing.RegisterRoute(nameof(SellerAnalyticsPage),typeof(SellerAnalyticsPage));
  Routing.RegisterRoute(nameof(SellerProfilePage),typeof(SellerProfilePage));
  Routing.RegisterRoute(nameof(BuyerLoginPage),typeof(BuyerLoginPage));
  Routing.RegisterRoute(nameof(BuyerRegisterPage),typeof(BuyerRegisterPage));
  Routing.RegisterRoute(nameof(BuyerHomePage),typeof(BuyerHomePage));
  Routing.RegisterRoute(nameof(BuyerCartPage),typeof(BuyerCartPage));
  Routing.RegisterRoute(nameof(BuyerOrdersPage),typeof(BuyerOrdersPage));
  Routing.RegisterRoute(nameof(BuyerFavoritesPage),typeof(BuyerFavoritesPage));
  Routing.RegisterRoute(nameof(BuyerProfilePage),typeof(BuyerProfilePage));
 }
}
