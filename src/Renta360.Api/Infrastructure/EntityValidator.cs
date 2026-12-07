using System.ComponentModel.DataAnnotations;

namespace Renta360.Api.Infrastructure;

/// <summary>Domain varlıklarındaki DataAnnotations kurallarını (ve IValidatableObject) çalıştırır.</summary>
public static class EntityValidator
{
    public static List<string> Validate(object entity)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(entity, new ValidationContext(entity), results, validateAllProperties: true);
        return results.Select(r => r.ErrorMessage ?? "Geçersiz değer.").Distinct().ToList();
    }
}
