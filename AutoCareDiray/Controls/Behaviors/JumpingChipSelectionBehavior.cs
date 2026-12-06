using Microsoft.Maui.Devices;

namespace AutoCareDiray.Controls.Behaviors
{
    public class JumpingChipSelectionBehavior : Behavior<HorizontalStackLayout>
    {
        private const string AnimationName = "ChipLiquidStretchAnimation";

        public static readonly BindableProperty SelectedItemProperty =
            BindableProperty.Create(
                nameof(SelectedItem),
                typeof(object),
                typeof(JumpingChipSelectionBehavior),
                propertyChanged: OnSelectedItemChanged);

        public static readonly BindableProperty IndicatorProperty =
            BindableProperty.Create(
                nameof(Indicator),
                typeof(VisualElement),
                typeof(JumpingChipSelectionBehavior),
                propertyChanged: OnIndicatorChanged);

        public static readonly BindableProperty ScrollContainerProperty =
            BindableProperty.Create(
                nameof(ScrollContainer),
                typeof(ScrollView),
                typeof(JumpingChipSelectionBehavior));

        public object? SelectedItem
        {
            get => GetValue(SelectedItemProperty);
            set => SetValue(SelectedItemProperty, value);
        }

        public VisualElement? Indicator
        {
            get => (VisualElement?)GetValue(IndicatorProperty);
            set => SetValue(IndicatorProperty, value);
        }

        public ScrollView? ScrollContainer
        {
            get => (ScrollView?)GetValue(ScrollContainerProperty);
            set => SetValue(ScrollContainerProperty, value);
        }

        private HorizontalStackLayout? _layout;
        private Border? _activeChip;

        protected override void OnAttachedTo(HorizontalStackLayout bindable)
        {
            base.OnAttachedTo(bindable);

            _layout = bindable;
            BindingContext = bindable.BindingContext;

            bindable.BindingContextChanged += OnLayoutBindingContextChanged;
            bindable.SizeChanged += OnLayoutSizeChanged;
            bindable.Loaded += OnLayoutLoaded;
            bindable.ChildAdded += OnLayoutChildAdded;
            bindable.ChildRemoved += OnLayoutChildRemoved;

            foreach (var chip in bindable.Children.OfType<Border>())
            {
                chip.SizeChanged += OnChipSizeChanged;
            }

            TrySyncInitialSelection();
        }

        protected override void OnDetachingFrom(HorizontalStackLayout bindable)
        {
            bindable.BindingContextChanged -= OnLayoutBindingContextChanged;
            bindable.SizeChanged -= OnLayoutSizeChanged;
            bindable.Loaded -= OnLayoutLoaded;
            bindable.ChildAdded -= OnLayoutChildAdded;
            bindable.ChildRemoved -= OnLayoutChildRemoved;

            foreach (var chip in bindable.Children.OfType<Border>())
            {
                chip.SizeChanged -= OnChipSizeChanged;
            }

            Indicator?.AbortAnimation(AnimationName);
            _layout = null;
            _activeChip = null;
            BindingContext = null;

            base.OnDetachingFrom(bindable);
        }

        private void OnLayoutBindingContextChanged(object? sender, EventArgs e)
        {
            if (_layout != null)
                BindingContext = _layout.BindingContext;
        }

        private void OnLayoutLoaded(object? sender, EventArgs e)
        {
            TrySyncInitialSelection();
        }

        private void OnLayoutSizeChanged(object? sender, EventArgs e)
        {
            TrySyncInitialSelection();
        }

        private void OnLayoutChildAdded(object? sender, ElementEventArgs e)
        {
            if (e.Element is Border chip)
            {
                chip.SizeChanged += OnChipSizeChanged;
            }

            TrySyncInitialSelection();
        }

        private void OnLayoutChildRemoved(object? sender, ElementEventArgs e)
        {
            if (e.Element is Border chip)
            {
                chip.SizeChanged -= OnChipSizeChanged;

                if (ReferenceEquals(_activeChip, chip))
                {
                    _activeChip = null;
                    if (Indicator != null)
                        Indicator.Opacity = 0;
                }
            }
        }

        private void OnChipSizeChanged(object? sender, EventArgs e)
        {
            if (sender is not Border chip || chip.Width <= 0 || SelectedItem == null)
                return;

            if (!Equals(chip.BindingContext, SelectedItem))
                return;

            // Первый показ после измерения чипа — ставим подсветку сразу без анимации
            if (_activeChip == null || Indicator?.Opacity == 0 || !ReferenceEquals(_activeChip, chip))
            {
                SyncSelection(animate: false);
                return;
            }

            // Если ширина активного чипа чуть изменилась (например, из-за Bold шрифта) — подгоняем индикатор
            if (Indicator != null && !Indicator.AnimationIsRunning(AnimationName))
            {
                Indicator.TranslationX = chip.X;
                Indicator.WidthRequest = chip.Width;
            }
        }

        private static void OnSelectedItemChanged(BindableObject bindable, object oldValue, object newValue)
        {
            if (bindable is JumpingChipSelectionBehavior behavior)
            {
                bool shouldAnimate = oldValue != null && behavior.Indicator?.Opacity > 0;
                behavior.SyncSelection(animate: shouldAnimate);
            }
        }

        private static void OnIndicatorChanged(BindableObject bindable, object oldValue, object newValue)
        {
            if (bindable is JumpingChipSelectionBehavior behavior)
            {
                behavior.TrySyncInitialSelection();
            }
        }

        private void TrySyncInitialSelection()
        {
            if (_activeChip == null || Indicator?.Opacity == 0)
            {
                SyncSelection(animate: false);
            }
        }

        private void SyncSelection(bool animate)
        {
            if (_layout == null || Indicator == null || SelectedItem == null)
                return;

            var targetChip = _layout.Children
                .OfType<Border>()
                .FirstOrDefault(chip => Equals(chip.BindingContext, SelectedItem));

            // Если чип ещё не отрисован, его подхватит OnChipSizeChanged сразу после измерения
            if (targetChip == null || targetChip.Width <= 0)
                return;

            if (ReferenceEquals(_activeChip, targetChip) && Indicator.Opacity > 0)
                return;

            UpdateChipStyles(targetChip);
            _activeChip = targetChip;

            double targetLeft = targetChip.X;
            double targetWidth = targetChip.Width;
            double targetRight = targetLeft + targetWidth;

            if (!animate || Indicator.Opacity == 0)
            {
                Indicator.AbortAnimation(AnimationName);
                Indicator.TranslationX = targetLeft;
                Indicator.TranslationY = 0;
                Indicator.ScaleY = 1;
                Indicator.WidthRequest = targetWidth;
                Indicator.Opacity = 1;

                if (ScrollContainer != null)
                {
                    _ = ScrollContainer.ScrollToAsync(targetChip, ScrollToPosition.MakeVisible, false);
                }

                return;
            }

            TriggerHaptic();

            double startLeft = Indicator.TranslationX;
            double startWidth = Indicator.WidthRequest > 0
                ? Indicator.WidthRequest
                : (Indicator.Width > 0 ? Indicator.Width : targetWidth);
            double startRight = startLeft + startWidth;

            bool movingRight = targetLeft >= startLeft;

            Indicator.AbortAnimation(AnimationName);

            var liquidAnimation = new Animation(t =>
            {
                double leadProgress = Easing.CubicOut.Ease(Math.Clamp(t / 0.62, 0, 1));
                double trailProgress = Easing.CubicInOut.Ease(Math.Clamp((t - 0.18) / 0.82, 0, 1));

                double currentLeft;
                double currentRight;

                if (movingRight)
                {
                    currentRight = Lerp(startRight, targetRight, leadProgress);
                    currentLeft = Lerp(startLeft, targetLeft, trailProgress);
                }
                else
                {
                    currentLeft = Lerp(startLeft, targetLeft, leadProgress);
                    currentRight = Lerp(startRight, targetRight, trailProgress);
                }

                Indicator.TranslationX = currentLeft;
                Indicator.WidthRequest = Math.Max(20, currentRight - currentLeft);

                double squeeze = Math.Sin(t * Math.PI);
                Indicator.ScaleY = 1.0 - (0.08 * squeeze);
            }, 0, 1);

            liquidAnimation.Commit(
                owner: Indicator,
                name: AnimationName,
                rate: 16,
                length: 340,
                finished: (_, _) =>
                {
                    Indicator.TranslationX = targetLeft;
                    Indicator.WidthRequest = targetWidth;
                    Indicator.ScaleY = 1;
                });

            if (ScrollContainer != null)
            {
                _ = ScrollContainer.ScrollToAsync(targetChip, ScrollToPosition.MakeVisible, true);
            }
        }

        private static double Lerp(double from, double to, double progress)
            => from + ((to - from) * progress);

        private void UpdateChipStyles(Border selectedChip)
        {
            if (_layout == null) return;

            var normalBorder = GetStyle("BorderVehicleChip");
            var selectedBorder = GetStyle("BorderVehicleChipSelected");
            var normalLabel = GetStyle("LabelVehicleChip");
            var selectedLabel = GetStyle("LabelVehicleChipSelected");

            foreach (var chip in _layout.Children.OfType<Border>())
            {
                bool isSelected = ReferenceEquals(chip, selectedChip);

                if (isSelected && selectedBorder != null)
                    chip.Style = selectedBorder;
                else if (!isSelected && normalBorder != null)
                    chip.Style = normalBorder;

                var label = FindLabel(chip.Content);
                if (label != null)
                {
                    if (isSelected && selectedLabel != null)
                        label.Style = selectedLabel;
                    else if (!isSelected && normalLabel != null)
                        label.Style = normalLabel;
                }
            }
        }

        private static Label? FindLabel(IView? content)
        {
            if (content is Label directLabel)
                return directLabel;

            if (content is Layout layout)
                return layout.Children.OfType<Label>().FirstOrDefault();

            return null;
        }

        private static Style? GetStyle(string key)
        {
            return Application.Current?.Resources.TryGetValue(key, out var value) == true
                ? value as Style
                : null;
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
            }
        }
    }
}