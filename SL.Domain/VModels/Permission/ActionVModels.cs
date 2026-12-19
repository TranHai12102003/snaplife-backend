namespace SL.Domain.VModels.Permission
{
    public sealed class ActionVModel
    {
        public long Id { get; set; }
        public string Name { get; set; } = null!;
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class ActionCreateRequest
    {
        public long Id { get; set; }
        public string Name { get; set; } = null!;
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class ActionUpdateRequest
    {
        public string Name { get; set; } = null!;
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
