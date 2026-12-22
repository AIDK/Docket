using Docket.Core.Reminders;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Reminders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Docket.IntegrationTests.Support;

internal static class RollerFactory
{
    public static RecurrenceRoller RollerFor(TestEnvironment env, TimeProvider clock, ReminderChangeNotifier changes)
        => new(env.Get<IDbContextFactory<DocketDbContext>>(), clock, changes, NullLogger<RecurrenceRoller>.Instance);
}
