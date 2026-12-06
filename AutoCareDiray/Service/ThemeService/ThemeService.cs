
using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.SettignsModel;
using System;
using System.Collections.Generic;
using System.Text;
#if ANDROID
using AndroidX.Core.View;
using AColor = Android.Graphics.Color;
#endif

namespace AutoCareDiray.Service.ThemeService
{
    public class ThemeService : IThemeService
    {
        private const string ThemeKey = "app_theme_mode";

        public EAppThemeMode GetSavedTheme()
        {
            int saved = Preferences.Default.Get(ThemeKey, (int)EAppThemeMode.System);
            return Enum.IsDefined(typeof(EAppThemeMode), saved)
                ? (EAppThemeMode)saved
                : EAppThemeMode.System;
        }

        public void SetTheme(EAppThemeMode mode)
        {
            Preferences.Default.Set(ThemeKey, (int)mode);
            ApplyTheme(mode);
        }

        public void ApplySavedTheme()
        {
            ApplyTheme(GetSavedTheme());
        }

        public bool IsDarkThemeActive()
        {
            if (Application.Current == null) return false;

            // RequestedTheme всегда возвращает реальную активную тему (Light или Dark),
            // даже если UserAppTheme == Unspecified
            return Application.Current.RequestedTheme == AppTheme.Dark;
        }
        public void UpdateSystemBars()
        {
#if ANDROID
            var activity = Platform.CurrentActivity;
            var window = activity?.Window;
            if (window == null) return;

            bool isDark = IsDarkThemeActive();

            // Цвет системных панелей совпадает с TabBar (низ) и фоном страницы (верх)
            var navBarColor = AColor.ParseColor(isDark ? "#0B0D12" : "#F3F5F9");
            var statusBarColor = AColor.ParseColor(isDark ? "#0B0D12" : "#F3F5F9");

            MainThread.BeginInvokeOnMainThread(() =>
            {
#pragma warning disable CA1422
                window.SetNavigationBarColor(navBarColor);
                window.SetStatusBarColor(statusBarColor);
#pragma warning restore CA1422

                // Отключаем принудительную белую полупрозрачную подложку Android 10+
                if (OperatingSystem.IsAndroidVersionAtLeast(29))
                {
                    window.NavigationBarContrastEnforced = false;
                }

                // Цвет самих системных иконок (true = тёмные кнопки, false = светлые кнопки)
                var controller = WindowCompat.GetInsetsController(window, window.DecorView);
                if (controller != null)
                {
                    controller.AppearanceLightNavigationBars = !isDark;
                    controller.AppearanceLightStatusBars = !isDark;
                }
            });
#endif
        }

        private void ApplyTheme(EAppThemeMode mode)
        {
            if (Application.Current == null) return;

            Application.Current.UserAppTheme = mode switch
            {
                EAppThemeMode.Light => AppTheme.Light,
                EAppThemeMode.Dark => AppTheme.Dark,
                _ => AppTheme.Unspecified // Подгружает тему с телефона
            };
        }
    }
}
