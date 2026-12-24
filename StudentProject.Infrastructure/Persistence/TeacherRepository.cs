using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using StudentProject.Application.Pagination;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Infrastructure.Persistence;

public class TeacherRepository : ITeacherRepository
{
    private readonly StudentProjectDbContext _context;

    public TeacherRepository(StudentProjectDbContext context)
    {
        _context = context;
    }

    public IQueryable<Teacher> GetAllAsNoTracking()
    {
        return _context.Teachers.AsNoTracking();
    }

    public async Task<Teacher?> GetByIdAsync(Guid id)
    {
        return await _context.Teachers.FindAsync(id);
    }

    public async Task<IEnumerable<Teacher>> GetAllAsync()
    {
        return await _context.Teachers.ToListAsync();
    }

    public async Task<Teacher?> GetByUsernameAsync(string username)
    {
        return await _context.Teachers.FirstOrDefaultAsync(t => t.Username == username);
    }

    public async Task AddAsync(Teacher teacher)
    {
        await _context.Teachers.AddAsync(teacher);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Teacher teacher)
    {
        _context.Teachers.Update(teacher);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid id)
    {
        var teacher = await _context.Teachers.FindAsync(id);
        if (teacher != null)
        {
            _context.Teachers.Remove(teacher);
            await _context.SaveChangesAsync();
        }
    }
}