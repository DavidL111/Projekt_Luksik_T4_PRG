namespace Projekt_Luksik_T4_PRG.Services
{
    public class ShopError(int status_code, string message) : Exception(message)
    {
        public int StatusCode { get; } = status_code;
    }
}
