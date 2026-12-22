using Projekt_Luksik_T4_PRG.Models;

namespace Projekt_Luksik_T4_PRG.Services
{
    public static class Validator
    {
        public const int MaxNameLength = 100;

        public static List<string> Validate(ProductData input)
        {
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(input.Name))
            {
                errors.Add("Název je povinný.");
            }
            else if (input.Name.Trim().Length > MaxNameLength)
            {
                errors.Add($"Název může mít nejvýše {MaxNameLength} znaků.");
            }

            if (input.Price <= 0)
            {
                errors.Add("Cena musí být větší než nula.");
            }

            if (input.Stock < 0)
            {
                errors.Add("Počet kusů nesmí být záporný.");
            }

            return errors;
        }
    }
}
