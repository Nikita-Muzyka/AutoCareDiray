using AutoCareDiray.Resources.Styles;
using AutoCareDiray.Shared.Interface;
using AutoCareDiray.View;
using System.Diagnostics;
namespace AutoCareDiray
{
    public partial class App : Application
    {
        private readonly IDataService _dataService;
        private readonly IThemeService _themeService;

        public App(IDataService dataService, IThemeService themeService)
        {
            InitializeComponent();

            _dataService = dataService;
            _themeService = themeService;

            // Применяем тему сразу при инициализации App
            _themeService.ApplySavedTheme();

            RequestedThemeChanged += (s, e) => _themeService.UpdateSystemBars();
        }


        //public void SetTheme(AppTheme theme)
        //{
        //    var themeDict = (ResourceDictionary)Application.Current.Resources["ThemeDictionary"];
        //    themeDict.MergedDictionaries.Clear();


        //    if (theme == AppTheme.Dark)
        //    {
        //        Resources.MergedDictionaries.Add(new Resources.Styles.ColorsCustomDark());
        //    }
        //    else
        //    {
        //        Resources.MergedDictionaries.Add(new Resources.Styles.ColorsCustomLight());
        //    }

        //    // Принудительно устанавливаем тему MAUI
        //    Application.Current.UserAppTheme = theme;
        //}

        protected override Window CreateWindow(IActivationState? activationState)
        {
            // 1. Сначала создаём/мигрируем БД — до того, как хоть одна страница обратится к SQLite
            _dataService.InitializeDatabase();

            // 2. Только потом создаём AppShell и окно
            var window = new Window(new AppShell());
            window.Created += (s, e) => _themeService.UpdateSystemBars();
            return window;
        }
    }
}