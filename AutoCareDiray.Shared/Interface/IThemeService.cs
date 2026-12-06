using AutoCareDiray.Shared.Models.SettignsModel;
using System;
using System.Collections.Generic;
using System.Text;

namespace AutoCareDiray.Shared.Interface
{
    public interface IThemeService
    {
        EAppThemeMode GetSavedTheme();
        void SetTheme(EAppThemeMode mode);
        void ApplySavedTheme();
        bool IsDarkThemeActive();
        void UpdateSystemBars();
    }
}
