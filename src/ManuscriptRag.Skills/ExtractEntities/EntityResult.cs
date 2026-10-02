namespace ManuscriptRag.Skills.ExtractEntities;

public class EntityResult
{
    public List<PersonEntity> Persons { get; set; } = new();
    public List<LocationEntity> Locations { get; set; } = new();
    public List<DateEntity> Dates { get; set; } = new();
    public List<OrganizationEntity> Organizations { get; set; } = new();
}

public class PersonEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Role { get; set; }
}

public class LocationEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Type { get; set; }
}

public class DateEntity
{
    public string Raw { get; set; } = string.Empty;
    public DateTime? ParsedDate { get; set; }
    public string? Calendar { get; set; }
}

public class OrganizationEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Type { get; set; }
}
