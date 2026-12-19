namespace SL.Domain.VModels.Permission
{
    public sealed class FunctionVModel
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Url { get; set; }
        public string? ParentId { get; set; }
        public int SortOrder { get; set; }
        public string? CssClass { get; set; }
        public bool IsActive { get; set; }
        public long SupportedMask { get; set; }
        public List<long> SupportedActionIds { get; set; } = new();
    }

    public sealed class FunctionTreeNodeVModel
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Url { get; set; }
        public string? ParentId { get; set; }
        public int SortOrder { get; set; }
        public string? CssClass { get; set; }
        public bool IsActive { get; set; }
        public long SupportedMask { get; set; }
        public List<long> SupportedActionIds { get; set; } = new();
        public List<FunctionTreeNodeVModel> Children { get; set; } = new();
    }

    public sealed class FunctionCreateRequest
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Url { get; set; }
        public string? ParentId { get; set; }
        public int SortOrder { get; set; }
        public string? CssClass { get; set; }
        public bool IsActive { get; set; } = true;
        public List<long>? ActionIds { get; set; }
    }

    public sealed class FunctionUpdateRequest
    {
        public string Name { get; set; } = null!;
        public string? Url { get; set; }
        public string? ParentId { get; set; }
        public int SortOrder { get; set; }
        public string? CssClass { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class AssignActionsToFunctionRequest
    {
        public List<long> ActionIds { get; set; } = new();
    }
}
