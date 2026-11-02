using AutoCareDiray.Shared.Interface;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microcharts;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoCareDiray.Shared.ViewModels.GraphsViewModel
{
    public partial class GraphsViewModel : BaseViewModel
    {
        [ObservableProperty]
        private Chart expensesChart;

       public GraphsViewModel(IDialogService dialog, IDataService data, INavigationService navigate, IMainThreadService mainThread) : base(dialog, data, navigate)
        {

        }

        [RelayCommand]
        public async Task InitilizeAsync()
        {      
            // Генерируем график
            GenerateExpenseChart();
        }

        private void GenerateExpenseChart()
        {
            // 1. Подготавливаем данные (Пока тестовые, потом подставишь из базы)
            var entries = new[]
            {
        new ChartEntry(15000)
        {
            Label = "Топливо",
            ValueLabel = "15 000 ₽",
            Color = SKColor.Parse("#B68D40") // Твой золотой/бронзовый цвет
        },
        new ChartEntry(8500)
        {
            Label = "Запчасти",
            ValueLabel = "8 500 ₽",
            Color = SKColor.Parse("#E57373") // Красный (поломки)
        },
        new ChartEntry(3200)
        {
            Label = "Мойка",
            ValueLabel = "3 200 ₽",
            Color = SKColor.Parse("#81C784") // Зеленый
        },
        new ChartEntry(1500)
        {
            Label = "Прочее",
            ValueLabel = "1 500 ₽",
            Color = SKColor.Parse("#9E9E9E") // Серый
        }
    };

            // 2. Настраиваем дизайн графика
            ExpensesChart = new DonutChart
            {
                Entries = entries,
                BackgroundColor = SKColors.Transparent, // Прозрачный фон под карточку
                LabelTextSize = 35f,                    // Размер текста
                LabelMode = LabelMode.RightOnly,        // Вывод легенды справа
                HoleRadius = 0.6f,                      // Толщина кольца (0.6 = тонкое стильное кольцо)
                AnimationDuration = TimeSpan.FromMilliseconds(800) // Плавная анимация при открытии
            };
        }
    }
}
