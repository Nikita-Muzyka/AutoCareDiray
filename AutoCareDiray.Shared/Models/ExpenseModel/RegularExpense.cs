using AutoCareDiray.Shared.Models.VehicleModel;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace AutoCareDiray.Shared.Models.ExpenseModel
{
    public class RegularExpense
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public string Title { get; set; } = string.Empty; // Например: "ОСАГО", "Транспортный налог", "Штраф"
        public decimal Cost { get; set; }
        public DateTime DateExpense { get; set; } // Дата оплаты/получения
        public DateTime? ExpirationDate { get; set; }
        public ExpenseCategory Category { get; set; }
        public string? Description { get; set; } // Заметки (например, номер постановления или полиса)
        public string CurrentCurrencySing { get; set; }

        [Required]
        public int VehicleId { get; set; }
        public Vehicle? Vehicle { get; set; }
    }
}
