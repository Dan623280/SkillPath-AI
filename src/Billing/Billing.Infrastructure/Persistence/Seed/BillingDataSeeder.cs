using Billing.Domain.Entities;
using Billing.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Seed;

public class BillingDataSeeder
{
    private readonly BillingDbContext _context;

    public BillingDataSeeder(BillingDbContext context)
    {
        _context = context;
    }

    public async Task SeedAsync(
        CancellationToken cancellationToken = default)
    {
        // Verificar si existe el plan Gratis.
        var freePlanExists = await _context.Plans
            .AnyAsync(p => p.Type == PlanType.Free, cancellationToken);

        if (!freePlanExists)
        {
            var freePlan = new Plan(
                PlanType.Free,
                "Gratis",
                "Acceso gratuito a las funcionalidades básicas.",
                0m,
                0);

            await _context.Plans.AddAsync(freePlan, cancellationToken);
        }

        // Verificar si existe el plan Premium.
        var premiumPlanExists = await _context.Plans
            .AnyAsync(p => p.Type == PlanType.Premium, cancellationToken);

        if (!premiumPlanExists)
        {
            var premiumPlan = new Plan(
                PlanType.Premium,
                "Premium",
                "Acceso a las funcionalidades y contenidos Premium.",
                19900m,
                30);

            await _context.Plans.AddAsync(premiumPlan, cancellationToken);
        }

        // Guardar únicamente si hay cambios.
        if (_context.ChangeTracker.HasChanges())
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}