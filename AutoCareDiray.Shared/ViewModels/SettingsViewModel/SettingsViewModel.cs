using CommunityToolkit.Mvvm.ComponentModel;
using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.SettignsModel;

namespace AutoCareDiray.Shared.ViewModels.SettingsViewModel
{
    public partial class SettingsViewModel : ObservableObject
    {
        private readonly IPreferencesService _preferencesService;
        private readonly IThemeService _themeService;
        private bool _isInitializing;

        [ObservableProperty]
        private string selectedDistanceUnit = string.Empty;

        [ObservableProperty]
        private string selectedVolumeUnit = string.Empty;

        [ObservableProperty]
        private string selectedMoneyUnit = string.Empty;

        [ObservableProperty]
        private string selectedThemeKey = string.Empty;

        public SettingsViewModel(IPreferencesService preferences, IThemeService theme)
        {
            _preferencesService = preferences;
            _themeService = theme;
            InitializeAsync();
        }

        private async void InitializeAsync()
        {
            await Task.Delay(50); // Ждём привязку RadioButtonGroup в UI

            _isInitializing = true;
            try
            {
                SelectedThemeKey = _themeService.GetSavedTheme().ToString();
                SelectedDistanceUnit = _preferencesService.GetUnitDistanseNumber().ToString();
                SelectedVolumeUnit = _preferencesService.GetUnitVolumeNumber().ToString();
                SelectedMoneyUnit = _preferencesService.GetDefaultMoney();
            }
            finally
            {
                _isInitializing = false;
            }
        }
        partial void OnSelectedThemeKeyChanged(string value)
        {
            if (_isInitializing || string.IsNullOrEmpty(value)) return;

            if (Enum.TryParse<EAppThemeMode>(value, out var mode))
            {
                ApplyThemeDeferredAsync(mode);
            }
        }
        private async void ApplyThemeDeferredAsync(EAppThemeMode mode)
        {
            // Даём анимации кнопки отыграть без блокировки главного потока
            await Task.Delay(180);
            _themeService.SetTheme(mode);
        }
        partial void OnSelectedDistanceUnitChanged(string value)
        {
            if (_isInitializing || string.IsNullOrEmpty(value)) return;

            if (int.TryParse(value, out var distanceUnit))
            {
                _preferencesService.SetUnitDistanse((EUnitDistance)distanceUnit);
            }
        }
        partial void OnSelectedVolumeUnitChanged(string value)
        {
            if (_isInitializing || string.IsNullOrEmpty(value)) return;

            if (int.TryParse(value, out var volumeUnit))
            {
                _preferencesService.SetUnitVolume((EUnitVolume)volumeUnit);
            }
        }
        partial void OnSelectedMoneyUnitChanged(string value)
        {
            if (_isInitializing || string.IsNullOrEmpty(value)) return;

            _preferencesService.SetDefault("UnitMoney", value);
        }
    }
}