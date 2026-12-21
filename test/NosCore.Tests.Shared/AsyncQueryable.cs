//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Query;

namespace NosCore.Tests.Shared
{
    public static class AsyncQueryable
    {
        // A DAO query only runs through EF's async operators, which an in-memory list does not support.
        public static IQueryable<T> AsAsyncQueryable<T>(this IEnumerable<T> source) => new InMemoryQuery<T>(source);

        private sealed class InMemoryQuery<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
        {
            public InMemoryQuery(IEnumerable<T> source) : base(source)
            {
            }

            public InMemoryQuery(Expression expression) : base(expression)
            {
            }

            IQueryProvider IQueryable.Provider => new Provider(this);

            public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
                new Enumerator(this.AsEnumerable().GetEnumerator());

            private sealed class Enumerator(IEnumerator<T> inner) : IAsyncEnumerator<T>
            {
                public T Current => inner.Current;

                public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(inner.MoveNext());

                public ValueTask DisposeAsync()
                {
                    inner.Dispose();
                    return ValueTask.CompletedTask;
                }
            }
        }

        private sealed class Provider(IQueryProvider inner) : IAsyncQueryProvider
        {
            public IQueryable CreateQuery(Expression expression)
            {
                var element = expression.Type.GetGenericArguments().First();
                return (IQueryable)(Activator.CreateInstance(typeof(InMemoryQuery<>).MakeGenericType(element), expression)
                    ?? throw new InvalidOperationException());
            }

            public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new InMemoryQuery<TElement>(expression);

            public object? Execute(Expression expression) => inner.Execute(expression);

            public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);

            public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
            {
                var result = typeof(TResult).GetGenericArguments().Single();
                var value = typeof(IQueryProvider).GetMethods()
                    .Single(m => m.Name == nameof(IQueryProvider.Execute) && m.IsGenericMethodDefinition)
                    .MakeGenericMethod(result).Invoke(inner, [expression]);
                return (TResult)(typeof(Task).GetMethod(nameof(Task.FromResult))?.MakeGenericMethod(result).Invoke(null, [value])
                    ?? throw new InvalidOperationException());
            }
        }
    }
}
