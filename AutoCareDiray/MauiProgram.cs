using AutoCareDiray.Service.Dialog;
using AutoCareDiray.Service.Navigation;
using AutoCareDiray.Service.PDF;
using AutoCareDiray.Service.PhotoPicker;
using AutoCareDiray.Shared.Data;
using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.ExpenseModel;
using AutoCareDiray.Shared.Models.Validation;
using AutoCareDiray.Shared.Service.Data;
using AutoCareDiray.Shared.Service.ValidationService;
using AutoCareDiray.Shared.ViewModels.JournalEventViewModel;
using AutoCareDiray.Shared.ViewModels.RepairViewModel;
using AutoCareDiray.Shared.ViewModels.VehicleViewModel;
using AutoCareDiray.View.ExpenseView;
using AutoCareDiray.View.JournalEventView;
using AutoCareDiray.View.RepairView;
using AutoCareDiray.View.VehicleView;
using CommunityToolkit.Maui;
using Microcharts.Maui;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection; // Добавьте эту строку
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Platform;


namespace AutoCareDiray
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {

            #region builder + settings Nug

            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                 .UseMauiCommunityToolkit()
                 .UseMicrocharts()
                 .ConfigureMauiHandlers(handlers =>
                 {
#if ANDROID
                     handlers.AddHandler<Shell, AutoCareDiray.Platforms.Android.CustomShellRenderer>();
                     handlers.AddHandler<Entry, Microsoft.Maui.Handlers.EntryHandler>();
                     handlers.AddHandler<Editor, Microsoft.Maui.Handlers.EditorHandler>();
                     handlers.AddHandler<Picker, Microsoft.Maui.Handlers.PickerHandler>();
                     handlers.AddHandler<SearchBar, Microsoft.Maui.Handlers.SearchBarHandler>();
                     //handlers.AddHandler<DatePicker, Microsoft.Maui.Handlers.DatePickerHandler>();
#endif
                 })
                 .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");

                    fonts.AddFont("Rubik-Regular.ttf", "RubikRegular");
                    fonts.AddFont("Rubik-Bold.ttf", "RubikBold");

                    fonts.AddFont("Montserrat-Regular.ttf", "MontserratRegular");
                    fonts.AddFont("Montserrat-Medium.ttf", "MontserratMedium");
                    fonts.AddFont("Montserrat-Bold.ttf", "MontserratBold");
                    fonts.AddFont("Montserrat-Light.ttf", "MontserratLight");
                    fonts.AddFont("Montserrat-Italic.ttf", "MontserratItalic");
                });




            #endregion

            #region Settings UI

            Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("Background", (handler, view) =>
            {
#if ANDROID
                var editText = handler.PlatformView;
                editText.Background = null;
                editText.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
                editText.SetBackgroundColor(Android.Graphics.Color.Transparent);
                editText.SetPadding(0, 0, 0, 0);
                editText.Gravity = Android.Views.GravityFlags.CenterVertical;

                // Отключаем обёртку Material 3 TextInputLayout (фиолетовую рамку и плавающий Placeholder)
                void StripTextInputLayout()
                {
                    Google.Android.Material.TextField.TextInputLayout? til =
                        handler.ContainerView as Google.Android.Material.TextField.TextInputLayout;

                    if (til == null)
                    {
                        var parent = editText.Parent;
                        while (parent != null)
                        {
                            if (parent is Google.Android.Material.TextField.TextInputLayout found)
                            {
                                til = found;
                                break;
                            }
                            parent = parent.Parent;
                        }
                    }

                    if (til != null)
                    {
                        til.BoxBackgroundMode = Google.Android.Material.TextField.TextInputLayout.BoxBackgroundNone;
                        til.BoxStrokeWidth = 0;
                        til.BoxStrokeWidthFocused = 0;
                        til.HintEnabled = false;
                        til.SetPadding(0, 0, 0, 0);

                        if (string.IsNullOrEmpty(editText.Hint) && !string.IsNullOrEmpty(view.Placeholder))
                            editText.Hint = view.Placeholder;
                    }
                }

                StripTextInputLayout();
                editText.Post(StripTextInputLayout);
#elif IOS
    handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
#elif WINDOWS
    handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
            });

            Microsoft.Maui.Handlers.PickerHandler.Mapper.AppendToMapping("Background", (handler, view) =>
            {
#if ANDROID
                handler.PlatformView.Background = null;
                handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
                handler.PlatformView.SetBackgroundColor(Android.Graphics.Color.Transparent);
                handler.PlatformView.SetPadding(0, 0, 0, 0);
                handler.PlatformView.Gravity = Android.Views.GravityFlags.CenterVertical;
#elif IOS
    handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
#elif WINDOWS
    handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
            });

            Microsoft.Maui.Handlers.DatePickerHandler.Mapper.AppendToMapping("Background", (handler, view) =>
            {
#if ANDROID
                handler.PlatformView.Background = null;
                handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
                handler.PlatformView.SetBackgroundColor(Android.Graphics.Color.Transparent);
                handler.PlatformView.SetPadding(0, 0, 0, 0);
                handler.PlatformView.Gravity = Android.Views.GravityFlags.CenterVertical;
#elif IOS
    handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
#elif WINDOWS
    handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
            });

            Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("Background", (handler, view) =>
            {
#if ANDROID
                handler.PlatformView.Background = null;
                handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
                handler.PlatformView.SetBackgroundColor(Android.Graphics.Color.Transparent);
                handler.PlatformView.SetPadding(0, 0, 0, 0);
#elif WINDOWS
    handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
            });

            #endregion

            #region Sqlite

            var DbPath = Path.Combine(FileSystem.AppDataDirectory, "acd.db");


            builder.Services.AddDbContext<AppDBContex>(options =>
            {
                options.UseSqlite($"Data Source={DbPath}");
                #if Debug
                options.EnableSensitiveDataLogging();
                options.LogTo(Console.WriteLine, LogLevel.Information);
                #endif
            },ServiceLifetime.Scoped);
            string baseAddress = "http://localhost:5286/";
            TimeSpan time = TimeSpan.FromSeconds(30);

            builder.Services.AddScoped<HttpClient>(sp =>
            {
                var handler = new HttpClientHandler
                {
                    UseProxy = false
                };

                var client = new HttpClient(handler)
                {
                    BaseAddress = new Uri(baseAddress),
                    Timeout = new TimeSpan(time.Ticks)
                };

                return client;
            });

            #endregion

            #region DI

            //builder.Services.AddScoped<IApiService, ApiService>();

            builder.Services.AddSingleton<IThemeService, AutoCareDiray.Service.ThemeService.ThemeService>();

            builder.Services.AddScoped<IDataService,DataService>();
            builder.Services.AddTransient<IDialogService,DialogService>();
            builder.Services.AddTransient<IValidatorService, ValidatorService>();
            builder.Services.AddSingleton<INavigationService,NavigationService>();
            builder.Services.AddTransient<IPhotoPicker,PhotoPicker>();
            builder.Services.AddTransient<IPdfService,PdfService>();
            builder.Services.AddTransient<IPreferencesService,AutoCareDiray.Service.PreferencesService.PreferencesService>();
            builder.Services.AddTransient<IUnitService, AutoCareDiray.Service.UnitService.UnitService>();
            builder.Services.AddTransient<IMainThreadService, AutoCareDiray.Service.MainThreadService.MainThreadService>();


            builder.Services.AddTransient<VehicleValidation>();
            builder.Services.AddTransient<RepairValidation>();
            builder.Services.AddTransient<RefillValidation>();



            builder.Services.AddTransient<ListVehicleView>();
            builder.Services.AddTransient<ListVehicleViewModel>();
            builder.Services.AddTransient<CardVehicleView>();
            builder.Services.AddTransient<CardVehicleViewModel>();
            builder.Services.AddTransient<CreateVehicleView>();
            builder.Services.AddTransient<CreateVehicleViewModel>();

            builder.Services.AddTransient<JournalEventView>();
            builder.Services.AddTransient<JournalEventViewModel>();

            builder.Services.AddTransient<GraphicsView>();
            builder.Services.AddTransient<AutoCareDiray.Shared.ViewModels.GraphsViewModel.GraphsViewModel>();

            builder.Services.AddTransient<AutoCareDiray.View.RefillView.CreateRefillView>();
            builder.Services.AddTransient<AutoCareDiray.Shared.ViewModels.RefillViewModel.CreateRefillViewModel>();
            builder.Services.AddTransient<AutoCareDiray.View.RefillView.CardRefillView>();
            builder.Services.AddTransient<AutoCareDiray.Shared.ViewModels.RefillViewModel.CardRefillViewModel>();

            builder.Services.AddTransient<AutoCareDiray.View.SettingsView.SettingsView>();
            builder.Services.AddTransient<AutoCareDiray.Shared.ViewModels.SettingsViewModel.SettingsViewModel>();

            builder.Services.AddTransient<CreateExpenseView>();
            builder.Services.AddTransient<AutoCareDiray.Shared.ViewModels.ExpenseViewModel.CreateExpenseViewModel>();


            builder.Services.AddTransient<CreateRepairView>();
            builder.Services.AddTransient<CreateRepairViewModel>();
            builder.Services.AddTransient<CardRepairView>();
            builder.Services.AddTransient<CardRepairViewModel>();

            #endregion

            #region debugsettings
#if DEBUG
            builder.Logging.AddDebug();
#endif
            #endregion

            return builder.Build();
        }
    }
}
