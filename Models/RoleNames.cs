namespace ConstructionProjectManagement.Models;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string ProjectDirector = "Project Director";
    public const string ProjectManager = "Project Manager";
    public const string SiteManager = "Site Manager";
    public const string SupervisingEngineer = "Supervising Engineer";
    public const string Worker = "Worker";
    public const string MaterialsStaff = "Materials Staff";
    public const string ClientRepresentative = "Client Representative";

    public static readonly string[] All =
    [
        Admin,
        ProjectDirector,
        ProjectManager,
        SiteManager,
        SupervisingEngineer,
        Worker,
        MaterialsStaff,
        ClientRepresentative
    ];
}
