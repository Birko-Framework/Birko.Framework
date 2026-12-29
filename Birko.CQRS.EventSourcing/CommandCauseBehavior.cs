using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Birko.CQRS.Pipeline;
using Birko.Data.EventSourcing.Events;

namespace Birko.CQRS.EventSourcing
{
    /// <summary>
    /// TASK-1087 (FEATURE-025 D8, D9): a pipeline step that opens a cause named after the command around its handler
    /// (<see cref="EventCauseScope"/>, TASK-1086), so every event the handler's writes produce is named after the command.
    /// Only the command's <see cref="RecordInCauseAttribute"/> properties are recorded, as text (invariant culture); nothing
    /// is recorded by default. The command's full type name is in the cause's context. Queries pass through untouched:
    /// they write nothing. Register it with <c>services.AddCommandCauses()</c>; without it nothing changes.
    /// </summary>
    public sealed class CommandCauseBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult> where TRequest : IRequest<TResult>
    {
        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> Recorded = new();

        public async Task<TResult> HandleAsync(TRequest request, Func<CancellationToken, Task<TResult>> next, CancellationToken cancellationToken = default)
        {
            if (next == null) throw new ArgumentNullException(nameof(next));
            if (request == null || !IsCommand(request.GetType())) return await next(cancellationToken).ConfigureAwait(false);

            var type = request.GetType();
            var parameters = Recorded.GetOrAdd(type, t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && p.GetCustomAttribute<RecordInCauseAttribute>() != null)
                    .ToArray())
                .ToDictionary(p => p.Name, p => (string?)Convert.ToString(p.GetValue(request), CultureInfo.InvariantCulture), StringComparer.Ordinal);
            var context = new Dictionary<string, string?>(StringComparer.Ordinal) { ["command"] = type.FullName };

            using (EventCauseScope.Begin(type.Name, parameters, context))
            {
                return await next(cancellationToken).ConfigureAwait(false);
            }
        }

        private static bool IsCommand(Type type)
            => typeof(ICommand).IsAssignableFrom(type)
               || type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>));
    }
}
