namespace AxiGitAPI.DTOs
{
    public class ExportedObjectsResponse
    {
        public string Account { get; set; } = string.Empty;

        public string Repo { get; set; } = string.Empty;

        public string Directory { get; set; } = string.Empty;

        public string Version { get; set; } = string.Empty;

        // The commit (or "main") the file was read from.
        public string Ref { get; set; } = string.Empty;

        // False when the package has no exportedobjects.json.
        public bool Found { get; set; }

        public List<ExportedObject> Tstructs { get; set; } = new();

        public List<ExportedObject> Iviews { get; set; } = new();
    }

    // One structure from exportedobjects.json: "ItemMast (itema)" gives
    // Caption "ItemMast" and Name "itema" (the transid / iview name).
    public class ExportedObject
    {
        public string Caption { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;
    }
}
