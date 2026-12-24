namespace StudentProject.Domain.Entities;

public class Grade
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty; // Primary1..Primary6, Prep1..Prep3, Secondary1..Secondary3
    public bool IsActive { get; set; } = true;
    public ICollection<Student> Students { get; set; } = new List<Student>();
    public ICollection<Video> Videos { get; set; } = new List<Video>();
}
