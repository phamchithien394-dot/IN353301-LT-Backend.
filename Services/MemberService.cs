using EduHub.Api.Data;
using EduHub.Api.Dtos;
using EduHub.Api.Mapping;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Api.Services;

public class MemberService : IMemberService
{
    private readonly AppDbContext _db;
    public MemberService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<MemberDto>> GetAllAsync(int page, int size)
        => await _db.Members
            .AsNoTracking()
            .OrderBy(m => m.FullName)
            .Skip((page - 1) * size).Take(size)
            .Select(m => new MemberDto(m.Id, m.FullName, m.Email))
            .ToListAsync();

    public async Task<MemberDto?> GetAsync(int id)
        => await _db.Members
            .AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new MemberDto(m.Id, m.FullName, m.Email))
            .FirstOrDefaultAsync();

    public async Task<ServiceResult<MemberDto>> CreateAsync(CreateMemberRequest request)
    {
        var entity = request.ToEntity();
        if (await _db.Members.AnyAsync(m => m.Email == entity.Email))
            return ServiceResult<MemberDto>.Conflict($"Email '{entity.Email}' is already in use.");

        _db.Members.Add(entity);
        await _db.SaveChangesAsync();
        return ServiceResult<MemberDto>.Ok(entity.ToDto());
    }
}
