#nullable enable
#pragma warning disable CS1591

using Morphant;
using DestinationMembers = Morphant.Generated.N_0659d37144c6c4103dcb6fcddd615e78.DestinationMembers;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.ConditionalNestedUpdate
{
    public sealed class Source
    {
        private int _calls;
        public bool Skip { get; set; }
        public bool Reuse { get; set; }
        public bool Blocked { get; set; }
        public string Reads { get; private set; } = "";
        public bool IsBlocked { get { Reads += "select "; return Blocked; } }
        public string Selection { get { Reads += "select "; return Reuse ? "reuse" : "replace"; } }
        public bool SkipName { get { Reads += "guard "; return Skip; } }
        public string Name { get { Reads += "name "; return " supplied "; } }
        public string SecondLabel { get { Reads += "label "; return "second"; } }

        public int ReadChild(string name)
        {
            Reads += $"child({name}) ";
            return ++_calls;
        }

        public int ReadChildAndSkip(ref bool skip)
        {
            skip = true;
            return ReadChild("ref");
        }
    }

    public sealed class Child
    {
        private int _id;
        public int Id { get => _id; set { _id = value; Writes++; } }
        public int Writes { get; private set; }
    }

    public sealed class Destination
    {
        private string _name;
        public Destination(string name = "initial")
        {
            _name = name.Trim();
            Child = name == "empty" ? null : new Child();
        }

        public string Name { get => _name; set { _name = value; Writes++; } }
        public int Writes { get; private set; }
        public Child? Child { get; }
    }

    [MorphantMapper]
    public partial class GuardFirst : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<int, Child>().Members(id => new() { Id = id });
            builder.Map<Source, Destination>()
                .Resolve((source, previous) =>
                {
                    if (previous.HasValue && source.Reuse) return previous.Value;
                    return new(ByConvention());
                })
                .Members((source, previous, result) =>
                {
                    if (source.SkipName) return new() { Name = Ignore() };
                    var members = new DestinationMembers();
                    Update<Child>(source.ReadChild(result.Name), members.Child);
                    return members;
                });
        }
    }

    [MorphantMapper]
    public partial class ConstructBeforeOmission : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Construct(source =>
                {
                    var blocked = source.IsBlocked;
                    if (blocked) throw new System.ArgumentException("blocked");
                    return new(ByConvention());
                })
                .Members(source =>
                {
                    if (source.SkipName) return new() { Name = Ignore() };
                    return new();
                });
    }

    [MorphantMapper]
    public partial class ResolveBeforeOmission : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Resolve((source, previous) =>
                {
                    if (source.IsBlocked) throw new System.ArgumentException("blocked");
                    if (previous.HasValue && source.Reuse) return previous.Value;
                    return new(ByConvention());
                })
                .Members(source =>
                {
                    if (source.SkipName) return new() { Name = Ignore() };
                    return new();
                });
    }

    [MorphantMapper]
    public partial class ConditionalArgumentAndMember : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Resolve((source, previous) =>
                {
                    if (previous.HasValue && source.Reuse) return previous.Value;
                    if (source.IsBlocked) return new(Ignore());
                    return new(ByConvention());
                })
                .Members(source =>
                {
                    if (source.SkipName) return new() { Name = Ignore() };
                    return new();
                });
    }

    [MorphantMapper]
    public partial class GuardedReuse : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Resolve((source, previous) =>
                {
                    switch (source.Selection)
                    {
                        case "reuse" when previous.HasValue: return previous.Value;
                        default: return new(ByConvention());
                    }
                })
                .Members(source =>
                {
                    if (source.SkipName) return new() { Name = Ignore() };
                    return new();
                });
    }

    [MorphantMapper]
    public partial class GuardedOutValue : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Resolve((source, previous) =>
                {
                    switch (source.Selection)
                    {
                        case "reuse" when previous.TryGetValue(out var current): return current;
                    }
                    return new(ByConvention());
                });
    }

    [MorphantMapper]
    public partial class ValueBeforeSiblingUpdate : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<int, Child>().Members(id => new() { Id = id });
            builder.Map<Source, Destination>()
                .Members(source =>
                {
                    if (source.SkipName) return new() { Name = " chosen " };
                    var members = new DestinationMembers();
                    Update<Child>(source.ReadChild("other"), members.Child);
                    return members;
                });
        }
    }

    [MorphantMapper]
    public partial class IgnoreBeforeResultLocal : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Resolve((source, previous) =>
                {
                    if (previous.HasValue && source.Reuse) return previous.Value;
                    return new(ByConvention());
                })
                .Members((source, previous, result) =>
                {
                    if (source.SkipName) return new() { Name = Ignore() };
                    var label = result.Name;
                    return new() { Name = label + "!" };
                });
    }

    [MorphantMapper]
    public partial class StoredGuard : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<int, Child>().Members(id => new() { Id = id });
            builder.Map<Source, Destination>()
                .Members((source, previous, result) =>
                {
                    var skip = source.SkipName;
                    var members = new DestinationMembers();
                    Update<Child>(source.ReadChild(result.Name), members.Child);
                    var label = source.SecondLabel;
                    Update<Child>(source.ReadChild(label), members.Child);
                    switch (skip)
                    {
                        case true: return new() { Name = Ignore() };
                    }
                    return members;
                });
        }
    }

    [MorphantMapper]
    public partial class UpdateFirst : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<int, Child>().Members(id => new() { Id = id });
            builder.Map<Source, Destination>(MappingMode.Update)
                .NullDestinationHandling(NullDestinationHandling.Throw)
                .Members((source, previous) =>
                {
                    var members = new DestinationMembers();
                    Update<Child>(source.ReadChild("first"), members.Child);
                    if (source.SkipName) return new() { Name = Ignore() };
                    return members;
                });
        }
    }

    [MorphantMapper]
    public partial class ChangedGuard : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<int, Child>().Members(id => new() { Id = id });
            builder.Map<Source, Destination>(MappingMode.Update)
                .NullDestinationHandling(NullDestinationHandling.Throw)
                .Members((source, previous) =>
                {
                    var skip = source.SkipName;
                    var members = new DestinationMembers();
                    Update<Child>(source.ReadChildAndSkip(ref skip), members.Child);
                    if (skip) return new() { Name = Ignore() };
                    return members;
                });
        }
    }

    [MorphantMapper]
    public partial class ThrowAfterUpdate : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<int, Child>().Members(id => new() { Id = id });
            builder.Map<Source, Destination>()
                .Members((source, previous, result) =>
                {
                    if (source.SkipName) return new() { Name = Ignore() };
                    if (source.Reuse) return new();

                    var members = new DestinationMembers();
                    Update<Child>(source.ReadChild(result.Name), members.Child);
                    Update<Child>(source.ReadChild("again"), members.Child);
                    throw new System.InvalidOperationException(result.Name);
                });
        }
    }

    [MorphantMapper]
    public partial class ThrowWithoutResult : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .Members(source => throw new System.InvalidOperationException(source.SecondLabel));
    }

    [MorphantMapper]
    public partial class ThrowAfterFactory : TypeMapper
    {
        protected override void Configure(MapperBuilder builder) =>
            builder.Map<Source, Destination>()
                .ResolveUsing((source, previous) => source.SkipName ? null :
                    previous.TryGetValue(out var current) && source.Reuse ? current : new Destination(source.Name))
                .Members((source, previous, result) =>
                {
                    var label = source.SecondLabel;
                    throw new System.InvalidOperationException(result.Name + label);
                });
    }

    [MorphantMapper]
    public partial class ThrowAfterTuple : TypeMapper
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Source, (int Id, string? Name)>()
                .Construct(source => new(source.ReadChild("id"), Ignore()))
                .Members(source => throw new System.InvalidOperationException(source.SecondLabel));
            builder.Map<Source, System.Tuple<int, string?>>()
                .Construct(source => new(source.ReadChild("id"), Ignore()))
                .Members(source => throw new System.InvalidOperationException(source.SecondLabel));
        }
    }
}
