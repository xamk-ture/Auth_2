using System.ComponentModel.DataAnnotations;

namespace ProductApi.Models.Dtos;

public class UpdateProductRequest
{
    [Required(ErrorMessage = "Tuotteen nimi on pakollinen")]
    [StringLength(200, ErrorMessage = "Nimi saa olla enintään 200 merkkiä")]
    public string Name { get; set; } = string.Empty;

    [Range(0.01, 99999.99, ErrorMessage = "Hinnan on oltava välillä 0.01–99999.99")]
    public decimal Price { get; set; }

    [StringLength(1000, ErrorMessage = "Kuvaus saa olla enintään 1000 merkkiä")]
    public string? Description { get; set; }
}
