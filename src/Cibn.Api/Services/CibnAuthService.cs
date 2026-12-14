using Cibn.Api.Data;
using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;
using Cibn.Api.Exceptions;
using Cibn.Api.Security;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

public sealed class CibnAuthService(CibnDbContext db, ITokenService tokens) : ICibnAuthService
{
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

    public async Task<LoginResponseDto> LoginAsync(LoginDto details, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(details.Email) || string.IsNullOrEmpty(details.Password))
        {
            throw new HttpException("Email and password are required", 400);
        }

        var member = await db.Members.FirstOrDefaultAsync(m => m.Email == details.Email, cancellationToken)
                     ?? throw new HttpException("Member with email doesnt exist", 404);

        if (!PasswordHasher.Verify(details.Password, member.Password))
        {
            throw new HttpException("Incorrect Email or password", 404);
        }

        var token = tokens.SignAccessToken(member);
        var refreshToken = tokens.SignRefreshToken(member);
        var now = DateTime.UtcNow;

        // One refresh token per member: logging in again replaces the stored one.
        var record = await db.RefreshTokens.FirstOrDefaultAsync(r => r.MemberId == member.MemberId, cancellationToken);
        if (record is null)
        {
            db.RefreshTokens.Add(new RefreshToken
            {
                MemberId = member.MemberId,
                Token = PasswordHasher.Hash(refreshToken),
                ExpiresAt = now.Add(RefreshTokenLifetime),
                Revoked = false,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }
        else
        {
            record.Token = PasswordHasher.Hash(refreshToken);
            record.ExpiresAt = now.Add(RefreshTokenLifetime);
            record.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);

        return ToLoginResponseDto(member, token, refreshToken);
    }

    public async Task<RegisterResponseDto> RegisterAsync(RegisterDto details, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(details.Email) || string.IsNullOrEmpty(details.Password))
        {
            throw new HttpException("Email and password are required", 400);
        }

        if (await db.Members.AnyAsync(m => m.Email == details.Email, cancellationToken))
        {
            throw new HttpException("Email is already in use", 404);
        }

        var member = ToMember(details);
        db.Members.Add(member);
        await db.SaveChangesAsync(cancellationToken);

        return new RegisterResponseDto { MemberId = member.MemberId, Email = member.Email };
    }

    public async Task<LoginResponseDto> RefreshTokenAsync(RefreshTokenDto details, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(details.RefreshToken))
        {
            throw new HttpException("jwt must be provided", 401);
        }

        var memberId = await tokens.ReadRefreshTokenMemberIdAsync(details.RefreshToken);

        var record = await db.RefreshTokens
                         .Include(r => r.Member)
                         .FirstOrDefaultAsync(r => r.MemberId == memberId, cancellationToken)
                     ?? throw new HttpException("Invalid refresh token", 401);

        if (DateTime.UtcNow > record.ExpiresAt)
        {
            db.RefreshTokens.Remove(record);
            await db.SaveChangesAsync(cancellationToken);
            throw new HttpException("Refresh token has expired", 401);
        }

        if (record.Revoked)
        {
            throw new HttpException("Refresh token has been revoked", 401);
        }

        if (!PasswordHasher.Verify(details.RefreshToken, record.Token) || record.Member is null)
        {
            throw new HttpException("Invalid refresh token", 401);
        }

        var token = tokens.SignAccessToken(record.Member);
        var refreshToken = tokens.SignRefreshToken(record.Member);
        var now = DateTime.UtcNow;

        record.Token = PasswordHasher.Hash(refreshToken);
        record.ExpiresAt = now.Add(RefreshTokenLifetime);
        record.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        return ToLoginResponseDto(record.Member, token, refreshToken);
    }

    private static LoginResponseDto ToLoginResponseDto(Member member, string token, string refreshToken) => new()
    {
        MemberId = member.MemberId,
        Title = member.Title,
        Email = member.Email,
        Token = token,
        RefreshToken = refreshToken,
    };

    /// <summary>Copies the registration fields that are persisted. (The request's <c>state</c> has no column and is ignored.)</summary>
    private static Member ToMember(RegisterDto request) => new()
    {
        Title = request.Title,
        Email = request.Email!,
        Password = PasswordHasher.Hash(request.Password!),
        Status = request.Status,
        PaymentStatus = request.PaymentStatus,
        BankName = request.BankName,
        Gender = request.Gender,
        Surname = request.Surname,
        FirstName = request.FirstName,
        OtherName = request.OtherName,
        OfficeEmail = request.OfficeEmail,
        Address = request.Address,
        Mobile = request.Mobile,
        Telephone = request.Telephone,
        OfficePhone = request.OfficePhone,
        Category = request.Category,
        Dob = request.Dob,
        Nin = request.Nin,
        Image = request.Image,
        RegDate = request.RegDate,
        RoomId = request.RoomId,
        Time = request.Time,
        BankAddress = request.BankAddress,
        BankCode = request.BankCode,
        ApplicantId = request.ApplicantId,
        Country = request.Country,
        StaffId = request.StaffId,
        Department = request.Department,
        Zone = request.Zone,
        McibYear = request.McibYear,
        FcibYear = request.FcibYear,
    };
}
