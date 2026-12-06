using Microsoft.Maui.Devices;

namespace AutoCareDiray.Controls.Behaviors
{
    public class TileRadioButton : RadioButton
    {
        public static readonly BindableProperty IconProperty =
            BindableProperty.Create(nameof(Icon), typeof(ImageSource), typeof(TileRadioButton));

        public static readonly BindableProperty SymbolProperty =
            BindableProperty.Create(nameof(Symbol), typeof(string), typeof(TileRadioButton), string.Empty);

        public static readonly BindableProperty SubtitleProperty =
            BindableProperty.Create(nameof(Subtitle), typeof(string), typeof(TileRadioButton), string.Empty);

        private VisualElement? _rootBorder;
        private VisualElement? _iconImage;
        private VisualElement? _activeDot;
        private VisualElement? _symbolBadge;
        private VisualElement? _checkBadge;
        private int _animationVersion;

        public ImageSource? Icon
        {
            get => (ImageSource?)GetValue(IconProperty);
            set => SetValue(IconProperty, value);
        }

        public string Symbol
        {
            get => (string)GetValue(SymbolProperty);
            set => SetValue(SymbolProperty, value);
        }

        public string Subtitle
        {
            get => (string)GetValue(SubtitleProperty);
            set => SetValue(SubtitleProperty, value);
        }

        public TileRadioButton()
        {
            CheckedChanged += OnTileCheckedChanged;
        }

        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _rootBorder = GetTemplateChild("RootBorder") as VisualElement;
            _iconImage = GetTemplateChild("IconImage") as VisualElement;
            _activeDot = GetTemplateChild("ActiveDot") as VisualElement;
            _symbolBadge = GetTemplateChild("SymbolBadge") as VisualElement;
            _checkBadge = GetTemplateChild("CheckBadge") as VisualElement;

            if (_activeDot != null)
                _activeDot.Scale = IsChecked ? 1 : 0;
        }

        private async void OnTileCheckedChanged(object? sender, CheckedChangedEventArgs e)
        {
            // Не запускаем анимацию до первой отрисовки контрола
            if (Width <= 0)
            {
                if (_activeDot != null)
                    _activeDot.Scale = e.Value ? 1 : 0;
                return;
            }

            int currentVersion = ++_animationVersion;

            try
            {
                if (e.Value)
                {
                    TriggerHaptic();
                    await PlaySelectedAnimationAsync(currentVersion);
                }
                else
                {
                    await PlayUnselectedAnimationAsync();
                }
            }
            catch
            {
                // Игнорируем отмену анимации при быстром уходе со страницы
            }
        }

        private async Task PlaySelectedAnimationAsync(int version)
        {
            var tasks = new List<Task>();

            // 1. Пружинящее нажатие всей карточки
            if (_rootBorder != null)
            {
                _rootBorder.CancelAnimations();
                tasks.Add(BounceCardAsync(_rootBorder));
            }

            // 2. Уникальная анимация для каждой иконки темы
            if (_iconImage != null)
            {
                _iconImage.CancelAnimations();
                _iconImage.Rotation = 0;
                _iconImage.RotationY = 0;
                _iconImage.Scale = 1;
                tasks.Add(AnimateThemeIconAsync(_iconImage, Value?.ToString(), version));
            }

            // 3. Выпрыгивание точки-индикатора в плитке темы
            if (_activeDot != null)
            {
                _activeDot.CancelAnimations();
                _activeDot.Scale = 0;
                tasks.Add(_activeDot.ScaleTo(1, 320, Easing.SpringOut));
            }

            // 4. Импульс монетки и галочки в карточках валют
            if (_symbolBadge != null)
            {
                _symbolBadge.CancelAnimations();
                tasks.Add(PulseAsync(_symbolBadge, 1.16, 110, 240));
            }

            if (_checkBadge != null)
            {
                _checkBadge.CancelAnimations();
                _checkBadge.Scale = 0.6;
                tasks.Add(_checkBadge.ScaleTo(1, 300, Easing.SpringOut));
            }

            await Task.WhenAll(tasks);
        }

        private async Task PlayUnselectedAnimationAsync()
        {
            if (_iconImage != null)
            {
                _iconImage.CancelAnimations();
                _iconImage.Rotation = 0;
                _iconImage.RotationY = 0;
                _iconImage.Scale = 1;
            }

            if (_activeDot != null)
            {
                _activeDot.CancelAnimations();
                await _activeDot.ScaleTo(0, 120, Easing.CubicIn);
            }
        }

        private async Task AnimateThemeIconAsync(VisualElement icon, string? themeKey, int version)
        {
            switch (themeKey)
            {
                case "Light":
                    // Солнце: поворот на 90° + вспышка масштаба
                    await Task.WhenAll(
                        icon.RotateTo(90, 420, Easing.SpringOut),
                        PulseAsync(icon, 1.24, 130, 260)
                    );
                    if (_animationVersion == version)
                        icon.Rotation = 0;
                    break;

                case "Dark":
                    // Луна: плавное покачивание маятником + импульс
                    await Task.WhenAll(
                        SwingMoonAsync(icon),
                        PulseAsync(icon, 1.18, 120, 250)
                    );
                    break;

                case "System":
                    // Система: 3D-переворот на 360°
                    await Task.WhenAll(
                        icon.RotateYTo(360, 440, Easing.CubicInOut),
                        PulseAsync(icon, 1.14, 160, 260)
                    );
                    if (_animationVersion == version)
                        icon.RotationY = 0;
                    break;

                default:
                    await PulseAsync(icon, 1.18, 120, 220);
                    break;
            }
        }

        private static async Task BounceCardAsync(VisualElement view)
        {
            await view.ScaleTo(0.94, 75, Easing.CubicOut);
            await view.ScaleTo(1.0, 260, Easing.SpringOut);
        }

        private static async Task PulseAsync(VisualElement view, double peakScale, uint upMs, uint downMs)
        {
            await view.ScaleTo(peakScale, upMs, Easing.CubicOut);
            await view.ScaleTo(1.0, downMs, Easing.SpringOut);
        }

        private static async Task SwingMoonAsync(VisualElement icon)
        {
            await icon.RotateTo(-24, 110, Easing.CubicOut);
            await icon.RotateTo(12, 130, Easing.CubicInOut);
            await icon.RotateTo(0, 190, Easing.SpringOut);
        }

        private static void TriggerHaptic()
        {
            try
            {
                if (HapticFeedback.Default.IsSupported)
                    HapticFeedback.Default.Perform(HapticFeedbackType.Click);
            }
            catch
            {
                // На устройствах без вибромотора или без разрешения VIBRATE тихо пропускаем
            }
        }
    }
}