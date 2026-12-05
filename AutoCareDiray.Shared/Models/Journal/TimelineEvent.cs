using AutoCareDiray.Shared.Models.ExpenseModel;
using AutoCareDiray.Shared.Models.RepairModel;
using AutoCareDiray.Shared.Models.SettignsModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoCareDiray.Shared.Models.Journal
{
    public class TimelineEvent
    {
        public int RecordId { get; set; } // Хранит Id оригинального ремонта или заправки
        public EventType Type { get; set; } // типы евентов
        public RepairCategory? RepairCategory { get; set; }
        public ExpenseCategory? ExpenseCategory { get; set; }

        public bool HasMileage => !string.IsNullOrWhiteSpace(Mileage);
        public bool HasSubtitle => !string.IsNullOrWhiteSpace(Subtitle);
        public bool HasExpirationDate => ExpirationDate.HasValue;

        public string CurrencySign { get; set; } = string.Empty;

        // Визуальные данные (то, что видит пользователь)
        public DateTime Date { get; set; }
        public DateTime? ExpirationDate { get; set; }
        public string Title { get; set; }      // название типа
        public string Subtitle { get; set; }   // "Лукойл • 40 л."

        public string Mileage { get; set; }   
        public decimal Cost { get; set; }      // Чтобы вывести сумму в карточке
        public string IconSource { get; set; }

        // Для красивого вывода суммы в XAML можно сделать готовое свойство:
        public string FormattedCost => $"-{Cost:N0} {CurrencySign}".Trim();

        public bool IsExpired => ExpirationDate.HasValue && ExpirationDate.Value.Date < DateTime.Today;

        public string ExpirationText => ExpirationDate.HasValue
    ? (IsExpired
        ? $"⚠️ Истёк: {ExpirationDate.Value:dd.MM.yyyy}"
        : $"⏳ Действует до: {ExpirationDate.Value:dd.MM.yyyy}")
    : string.Empty;
    }
}
