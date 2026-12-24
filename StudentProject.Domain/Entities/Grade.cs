using System;
using System.ComponentModel.DataAnnotations;

namespace StudentProject.Domain.Entities;

public class Grade
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string Name { get; set; } = string.Empty; // e.g., Primary1, Prep2, Secondary3

    public bool IsActive { get; set; }

    public ICollection<Student> Students { get; set; } = new List<Student>();

    public ICollection<Video> Videos { get; set; } = new List<Video>();
}