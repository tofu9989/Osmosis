namespace Osmosis.Api.Data;

public class Department
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public Guid? HeadId { get; set; }
    public User? Head { get; set; }
}
