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
        public string Reads { get; private set; } = "";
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
}
