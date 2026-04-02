using System.ComponentModel.DataAnnotations;

namespace ProductApi.Models.Dtos;

public class UpdateCategoryRequest
{
    [Required(ErrorMessage = "Kategorian nimi on pakollinen")]
    [StringLength(100, ErrorMessage = "Nimi saa olla enintään 100 merkkiä")]
    public string Name { get; set; } = string.Empty;
}
