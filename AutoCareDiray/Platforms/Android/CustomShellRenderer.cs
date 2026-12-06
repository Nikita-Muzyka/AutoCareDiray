using Android.Content.Res;
using Android.Graphics.Drawables;
using Android.Views;
using AndroidX.Core.View;
using Google.Android.Material.BottomNavigation;
using Google.Android.Material.Navigation;
using Microsoft.Maui.Controls.Handlers.Compatibility;
using Microsoft.Maui.Controls.Platform.Compatibility;
using AColor = Android.Graphics.Color;
using AView = Android.Views.View;

namespace AutoCareDiray.Platforms.Android
{
    public class CustomShellRenderer : ShellRenderer
    {
        protected override IShellBottomNavViewAppearanceTracker CreateBottomNavViewAppearanceTracker(ShellItem shellItem)
        {
            return new CustomBottomNavAppearanceTracker(this, shellItem);
        }
    }

    internal class CustomBottomNavAppearanceTracker : ShellBottomNavViewAppearanceTracker
    {
        public CustomBottomNavAppearanceTracker(IShellContext shellContext, ShellItem shellItem)
            : base(shellContext, shellItem)
        {
        }

        public override void SetAppearance(BottomNavigationView bottomView, IShellAppearanceElement appearance)
        {
            base.SetAppearance(bottomView, appearance);

            bool isDark = Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
            float density = bottomView.Resources?.DisplayMetrics?.Density ?? 2f;
            int Dp(float value) => (int)(value * density);

            // Палитра Carbon & Signal Amber
            var pageBg = AColor.ParseColor(isDark ? "#0B0D12" : "#F3F5F9");
            var barBg = AColor.ParseColor(isDark ? "#141821" : "#FFFFFF");
            var strokeColor = AColor.ParseColor(isDark ? "#252D3D" : "#E1E6EF");
            var pillColor = AColor.ParseColor(isDark ? "#2BF59E0B" : "#1FD9620B");

            // 1. Фон под капсулой в цвет страницы
            if (bottomView.Parent is ViewGroup parent)
            {
                parent.SetBackgroundColor(pageBg);
                parent.SetClipChildren(false);
                parent.SetClipToPadding(false);
            }

            // 2. Убираем лишнюю высоту Material 3 и центрируем иконки по вертикали
            bottomView.SetMinimumHeight(Dp(60));
            bottomView.ItemIconSize = Dp(30);
            bottomView.ItemPaddingTop = Dp(12);
            bottomView.ItemPaddingBottom = Dp(12);

            // Только иконки — капсула получается максимально компактной и симметричной
            // (если нужны подписи, замени на LabelVisibilityLabeled и убери SetMinimumHeight)
            bottomView.LabelVisibilityMode = NavigationBarView.LabelVisibilityUnlabeled;

            // 3. Янтарный индикатор вокруг активной иконки
            bottomView.ItemActiveIndicatorEnabled = true;
            bottomView.ItemActiveIndicatorWidth = Dp(58);
            bottomView.ItemActiveIndicatorHeight = Dp(36);
            bottomView.ItemActiveIndicatorColor = ColorStateList.ValueOf(pillColor);

            // 4. Полностью круглая форма пилюли (Dp(100) автоматически закругляет края в идеальный полукруг)
            var shape = new GradientDrawable();
            shape.SetShape(ShapeType.Rectangle);
            shape.SetColor(barBg);
            shape.SetStroke(Math.Max(1, Dp(1)), strokeColor);
            shape.SetCornerRadius(Dp(100));

            bottomView.Background = shape;
            bottomView.OutlineProvider = ViewOutlineProvider.Background;
            bottomView.ClipToOutline = true;
            bottomView.Elevation = Dp(6);

            // 5. Перехватываем WindowInsets, чтобы убрать пустую область снизу и поднять капсулу над кнопками Android
            ViewCompat.SetOnApplyWindowInsetsListener(
                bottomView,
                new FloatingCapsuleInsetsListener(
                    sideMargin: Dp(16),
                    topMargin: Dp(6),
                    bottomMargin: Dp(12),
                    sidePadding: Dp(10)));

            ViewCompat.RequestApplyInsets(bottomView);
        }
    }

    internal class FloatingCapsuleInsetsListener : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        private readonly int _sideMargin;
        private readonly int _topMargin;
        private readonly int _bottomMargin;
        private readonly int _sidePadding;

        public FloatingCapsuleInsetsListener(int sideMargin, int topMargin, int bottomMargin, int sidePadding)
        {
            _sideMargin = sideMargin;
            _topMargin = topMargin;
            _bottomMargin = bottomMargin;
            _sidePadding = sidePadding;
        }

        public WindowInsetsCompat OnApplyWindowInsets(AView v, WindowInsetsCompat insets)
        {
            var systemBars = insets.GetInsets(WindowInsetsCompat.Type.SystemBars());

            // Внутри капсулы нижнего системного отступа быть не должно
            v.SetPadding(_sidePadding, 0, _sidePadding, 0);

            // Поднимаем всю капсулу целиком над системной навигацией Android
            if (v.LayoutParameters is ViewGroup.MarginLayoutParams lp)
            {
                lp.Width = ViewGroup.LayoutParams.MatchParent;
                lp.Height = ViewGroup.LayoutParams.WrapContent;
                lp.SetMargins(_sideMargin, _topMargin, _sideMargin, systemBars.Bottom + _bottomMargin);
                v.LayoutParameters = lp;
            }

            // Не даём Material BottomNavigationView заново добавить свой paddingBottom
            return WindowInsetsCompat.Consumed;
        }
    }
}