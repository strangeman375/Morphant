using Morphant.Exceptions;

namespace Morphant.Context;

internal sealed class MappingScope
{
    private readonly IServiceProvider? _serviceProvider;
    private bool _isCompleted;

    public MappingScope(IServiceProvider? serviceProvider = null)
    {
        _serviceProvider = serviceProvider;
    }

    public MappingContext Bind<TSource, TDestination>(
        MappingOperation operation,
        ITypeMapper<TSource, TDestination> mapper) =>
        new(operation, new ScopedMapper<TSource, TDestination>(this, mapper));

    public void Complete() => _isCompleted = true;

    public ITypeMapper<TSource, TDestination> Resolve<TSource, TDestination>(
        MappingOperation operation,
        out MappingContext context)
    {
        if (_serviceProvider is null)
        {
            throw MappingNotFoundException.ForStandalone(
                operation,
                typeof(TSource),
                typeof(TDestination));
        }

        var serviceType =
            typeof(IEnumerable<ITypeMapper<TSource, TDestination>>);
        var service = _serviceProvider.GetService(serviceType);

        if (service is not
            IEnumerable<ITypeMapper<TSource, TDestination>> candidates)
        {
            throw new MappingNotFoundException(
                operation,
                typeof(TSource),
                typeof(TDestination));
        }

        using var enumerator = candidates.GetEnumerator();

        if (!enumerator.MoveNext())
        {
            throw new MappingNotFoundException(
                operation,
                typeof(TSource),
                typeof(TDestination));
        }

        var candidate = enumerator.Current;

        if (enumerator.MoveNext())
        {
            throw new AmbiguousMappingException(
                operation,
                typeof(TSource),
                typeof(TDestination));
        }

        if (candidate is null)
        {
            throw new InvalidMappingRegistrationException(
                operation,
                typeof(TSource),
                typeof(TDestination));
        }

        context = Bind(operation, candidate);
        return candidate;
    }

    private void ThrowIfCompleted<TSource, TDestination>(
        MappingOperation operation)
    {
        if (_isCompleted)
        {
            throw new MappingScopeCompletedException(
                operation,
                typeof(TSource),
                typeof(TDestination));
        }
    }

    private sealed class ScopedMapper<TCurrentSource, TCurrentDestination> : IMapper
    {
        private readonly MappingScope _scope;
        private readonly ITypeMapper<TCurrentSource, TCurrentDestination> _current;

        public ScopedMapper(
            MappingScope scope,
            ITypeMapper<TCurrentSource, TCurrentDestination> current)
        {
            _scope = scope;
            _current = current;
        }

        public TDestination Map<TSource, TDestination>(TSource? source)
        {
            var mapper = Resolve<TSource, TDestination>(MappingOperation.Create, out var context);
            return mapper.Create(source, context);
        }

        public TDestination Map<TSource, TDestination>(
            TSource? source,
            TDestination? destination)
        {
            var mapper = Resolve<TSource, TDestination>(MappingOperation.Update, out var context);
            return mapper.Update(source, destination, context);
        }

        private ITypeMapper<TSource, TDestination> Resolve<TSource, TDestination>(
            MappingOperation operation,
            out MappingContext context)
        {
            _scope.ThrowIfCompleted<TSource, TDestination>(operation);

            if (_current is ITypeMapper<TSource, TDestination> local &&
                (_current is TypeMapper generated
                    ? generated.Supports(typeof(TSource), typeof(TDestination))
                    : typeof(TSource) == typeof(TCurrentSource) &&
                      typeof(TDestination) == typeof(TCurrentDestination)))
            {
                context = new MappingContext(operation, this);
                return local;
            }

            return _scope.Resolve<TSource, TDestination>(operation, out context);
        }
    }
}
