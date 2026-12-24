using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using StudentProject.Application.Pagination;
using StudentProject.Domain.Entities;
using StudentProject.Domain.Interfaces;

namespace StudentProject.Infrastructure.Persistence;

public class VideoRepository : IVideoRepository
{
    private readonly StudentProjectDbContext _context;

    public VideoRepository(StudentProjectDbContext context)
    {
        _context = context;
    }

    public IQueryable<Video> GetAllAsNoTracking()
    {
        return _context.Videos.AsNoTracking();
    }

    public async Task<Video?> GetByIdAsync(Guid id)
    {
        return await _context.Videos.FindAsync(id);
    }

    public async Task<IEnumerable<Video>> GetByGradeAsync(Guid gradeId)
    {
        return await _context.Videos.Where(v => v.GradeId == gradeId).ToListAsync();
    }

    public async Task<IEnumerable<Video>> GetByTeacherAsync(Guid teacherId)
    {
        return await _context.Videos.Where(v => v.TeacherId == teacherId).ToListAsync();
    }

    public async Task AddAsync(Video video)
    {
        await _context.Videos.AddAsync(video);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Video video)
    {
        _context.Videos.Update(video);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid id)
    {
        var video = await _context.Videos.FindAsync(id);
        if (video != null)
        {
            _context.Videos.Remove(video);
            await _context.SaveChangesAsync();
        }
    }
}