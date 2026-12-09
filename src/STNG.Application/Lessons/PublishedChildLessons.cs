using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace STNG.Lessons;

public class PublishedChildLessons(IRepository<SelfStudyAccess,Guid> grants, IRepository<Lesson,Guid> lessons,
    IAsyncQueryableExecuter queries) : ITransientDependency
{
    public async Task<Guid?> CurrentRevisionAsync(Guid child, Guid family, Guid lesson, CancellationToken token)
    {
        var access = await grants.GetQueryableAsync();
        var library = await lessons.GetQueryableAsync();
        var available = from item in library
                        join grant in access on item.CurrentRevisionId equals (Guid?)grant.RevisionId
                        where item.Id == lesson && item.FamilyId == family && item.ArchivedAt == null && grant.ChildId == child
                        select item.CurrentRevisionId;
        return await queries.SingleOrDefaultAsync(available,token);
    }
}
