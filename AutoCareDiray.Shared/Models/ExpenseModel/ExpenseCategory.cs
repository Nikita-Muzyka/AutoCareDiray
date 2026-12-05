using System;
using System.Collections.Generic;
using System.Text;

namespace AutoCareDiray.Shared.Models.ExpenseModel
{
    public enum ExpenseCategory
    {
        Insurance,  // Страховка (ОСАГО/КАСКО)
        Tax,        // Налог
        Fine,       // Штрафы
        Wash,       // Мойка/Детейлинг
        Parking,    // Парковка/Платная дорога
        Other       // Прочее
    }
}
