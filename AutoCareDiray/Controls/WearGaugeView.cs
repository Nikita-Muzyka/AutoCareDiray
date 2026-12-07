namespace AutoCareDiray.Controls
{
    public class WearGaugeView : GraphicsView, IDrawable
    {
        public static readonly BindableProperty ProgressProperty =
            BindableProperty.Create(
                nameof(Progress),
                typeof(double),
                typeof(WearGaugeView),
                0.0,
                propertyChanged: OnVisualPropertyChanged);

        public static readonly BindableProperty TrackColorProperty =
            BindableProperty.Create(
                nameof(TrackColor),
                typeof(Color),
                typeof(WearGaugeView),
                Color.FromArgb("#2A2F3A"),
                propertyChanged: OnVisualPropertyChanged);

        public static readonly BindableProperty StrokeWidthProperty =
            BindableProperty.Create(
                nameof(StrokeWidth),
                typeof(float),
                typeof(WearGaugeView),
                8f,
                propertyChanged: OnVisualPropertyChanged);

        public double Progress
        {
            get => (double)GetValue(ProgressProperty);
            set => SetValue(ProgressProperty, value);
        }

        public Color TrackColor
        {
            get => (Color)GetValue(TrackColorProperty);
            set => SetValue(TrackColorProperty, value);
        }

        public float StrokeWidth
        {
            get => (float)GetValue(StrokeWidthProperty);
            set => SetValue(StrokeWidthProperty, value);
        }

        public WearGaugeView()
        {
            Drawable = this;
        }

        private static void OnVisualPropertyChanged(BindableObject bindable, object oldValue, object newValue)
        {
            if (bindable is WearGaugeView gauge)
                gauge.Invalidate();
        }

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            float size = Math.Min(dirtyRect.Width, dirtyRect.Height) - StrokeWidth - 4f;
            if (size <= 0) return;

            float x = (dirtyRect.Width - size) / 2f;
            float y = (dirtyRect.Height - size) / 2f;

            // 270°-дуга в стиле приборной панели: старт на 7:30 (225°), финиш на 4:30 (-45°)
            const float startAngle = 225f;
            const float totalSweep = 270f;

            canvas.StrokeSize = StrokeWidth;
            canvas.StrokeLineCap = LineCap.Round;

            // Фоновая дорожка
            canvas.StrokeColor = TrackColor;
            canvas.DrawArc(x, y, size, size, startAngle, startAngle - totalSweep, clockwise: true, closed: false);

            // Активная дуга износа
            float clamped = (float)Math.Clamp(Progress, 0.0, 1.0);
            if (clamped <= 0.005f) return;

            canvas.StrokeColor = GetWearColor(clamped);
            float endAngle = startAngle - (totalSweep * clamped);
            canvas.DrawArc(x, y, size, size, startAngle, endAngle, clockwise: true, closed: false);
        }

        private static Color GetWearColor(float progress)
        {
            if (progress >= 0.90f)
                return Color.FromArgb("#EF4444"); // Критический износ (красный)

            if (progress >= 0.70f)
                return Color.FromArgb("#F59E0B"); // Скоро замена (Signal Amber)

            return Color.FromArgb("#22C55E");     // В норме (изумрудный)
        }
    }
}