namespace MyG.SiparisForm.Models;

/// <summary>
/// Excel/PDF formunun başlığında görünen firma bilgileri. Ortak klasördeki firma.json'da saklanır.
/// </summary>
public sealed class CompanyProfile
{
    public string FormTitle { get; set; } = "MALZEME TALEP FORMU";
    public string CompanyName { get; set; } = "";
    public string Address { get; set; } = "";
    public string TaxOffice { get; set; } = "";
    public string TaxNumber { get; set; } = "";
    public string Contact { get; set; } = "";

    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(CompanyName) && string.IsNullOrWhiteSpace(Address) &&
        string.IsNullOrWhiteSpace(TaxOffice) && string.IsNullOrWhiteSpace(TaxNumber) &&
        string.IsNullOrWhiteSpace(Contact);
}
