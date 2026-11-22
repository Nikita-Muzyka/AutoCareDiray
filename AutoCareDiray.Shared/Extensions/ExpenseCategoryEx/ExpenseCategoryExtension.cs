using AutoCareDiray.Shared.Models.ExpenseModel;
using AutoCareDiray.Shared.Models.Journal;
using System;
using System.Collections.Generic;
using System.Text;

namespace AutoCareDiray.Shared.Extensions.ExpenseCategoryEx
{
    public static class ExpenseCategoryExtension
    {
        public static string GetExpenseCategoryName(this ExpenseCategory eventType)
        {
            return eventType switch
            {
                ExpenseCategory.Insurance => "Страховка (ОСАГО/КАСКО)",
                ExpenseCategory.Tax => "Налог",
                ExpenseCategory.Fine => "Штраф",
                ExpenseCategory.Wash => "Мойка/Детейлинг",
                ExpenseCategory.Parking => "Парковка/Платная дорога",
                _ => "Прочее"
            };
        }
    }
}
