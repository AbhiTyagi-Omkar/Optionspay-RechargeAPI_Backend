using Microsoft.EntityFrameworkCore;
using RechargeAPI.Domain.Enums;
using RechargeAPI.Infrastructure.Persistence;

namespace RechargeAPI.Application.Services;

public interface ICommissionService
{
    Task<decimal> CalculateCommissionAsync(long userId, int operatorId, int? circleId, decimal amount);
}

public class CommissionService : ICommissionService
{
    private readonly AppDbContext _db;

    public CommissionService(AppDbContext db) => _db = db;

    public async Task<decimal> CalculateCommissionAsync(long userId, int operatorId, int? circleId, decimal amount)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return 0;

        // 1. Check special commission for this user + operator
        var special = await _db.SpecialCommissions
            .Where(s => s.UserId == userId && s.OperatorId == operatorId && s.IsActive
                && (s.ValidFrom == null || s.ValidFrom <= DateTime.UtcNow)
                && (s.ValidTo == null || s.ValidTo >= DateTime.UtcNow))
            .FirstOrDefaultAsync();

        if (special != null) return Calculate(special.CommType, special.CommValue, amount);

        // 2. Check commission slab for user type + operator + circle
        var slab = await _db.CommissionSlabs
            .Where(s => s.UserType == user.UserType && s.OperatorId == operatorId
                && (s.CircleId == null || s.CircleId == circleId)
                && s.IsActive
                && (s.MinAmount == null || amount >= s.MinAmount)
                && (s.MaxAmount == null || amount <= s.MaxAmount))
            .OrderByDescending(s => s.CircleId) // specific circle first
            .FirstOrDefaultAsync();

        if (slab != null) return Calculate(slab.CommType, slab.CommValue, amount);

        // 3. Generic slab (no operator/circle filter)
        var genericSlab = await _db.CommissionSlabs
            .Where(s => s.UserType == user.UserType && s.OperatorId == null && s.IsActive)
            .FirstOrDefaultAsync();

        if (genericSlab != null) return Calculate(genericSlab.CommType, genericSlab.CommValue, amount);

        return 0;
    }

    private static decimal Calculate(CommissionType type, decimal value, decimal amount)
        => type == CommissionType.Flat ? value : Math.Round(amount * value / 100, 2);
}
