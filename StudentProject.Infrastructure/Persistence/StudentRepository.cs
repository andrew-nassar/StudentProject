using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using StudentProject.Application.Pagination;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Infrastructure.Persistence;

public class StudentRepository : IStudentRepository
{
    private readonly StudentProjectDbContext _context;

    public StudentRepository(StudentProjectDbContext context)
    {
        _context = context;
    }

    public IQueryable<Student> GetAllAsNoTracking()
    {
        return _context.Students.AsNoTracking();
    }

    public async Task<Student?> GetByIdAsync(Guid id)
    {
        return await _context.Students.FindAsync(id);
    }

    public async Task<IEnumerable<Student>> GetAllAsync()
    {
        return await _context.Students.ToListAsync();
    }

    public async Task<IEnumerable<Student>> GetByGradeAsync(Guid gradeId)
    {
        return await _context.Students.Where(s => s.GradeId == gradeId).ToListAsync();
    }

    public async Task AddAsync(Student student)
    {
        await _context.Students.AddAsync(student);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Student student)
    {
        _context.Students.Update(student);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid id)
    {
        var student = await _context.Students.FindAsync(id);
        if (student != null)
        {
            _context.Students.Remove(student);
            await _context.SaveChangesAsync();
        }
    }
}