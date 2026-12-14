using Cibn.Api.Data;
using Cibn.Api.Entities;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

public sealed class CibnPaymentCategoryService(CibnDbContext db) : ICibnPaymentCategoryService
{
    public Task<List<PaymentCategory>> GetAllAsync(CancellationToken cancellationToken = default) =>
        db.PaymentCategories.AsNoTracking().OrderBy(category => category.Id).ToListAsync(cancellationToken);
}
