#nullable enable
using System;

namespace Morphant.Generator.IntegrationTests.CSharp9.Scenarios.IncludedReceiverCast
{
    public sealed class Details { public string? Name { get; set; } }
    public class Base { public Details? After { get; set; } }
    public sealed class Derived : Base
    {
        public new Details After => throw new InvalidOperationException("The hidden getter was selected.");
    }

    public sealed class Box<T> where T : Base
    {
        private readonly T? _tail;
        public Box(T? tail) => _tail = tail;
        public int Reads { get; private set; }
        public T? Tail { get { Reads++; return _tail; } }
    }

    public sealed class Destination { public string? Name { get; set; } }
    public sealed class Holder<T> where T : Base
    {
        private readonly T head;
        public Holder(T head) => this.head = head;
        public int Reads { get; private set; }
        public T Head { get { Reads++; return head; } }
    }

    public sealed class Envelope<T> where T : Base
    {
        private readonly Holder<T>? holder;
        public Envelope(Holder<T>? holder) => this.holder = holder;
        public int Reads { get; private set; }
        public Holder<T>? Optional { get { Reads++; return holder; } }
    }

    public abstract class Family<T> : TypeMapper where T : Base
    {
        protected override void Configure(MapperBuilder builder)
        {
            builder.Map<Box<T>, Destination>().IncludeMembers(source => source.Tail?.After);
            builder.Map<Envelope<T>, Destination>().IncludeMembers(source => source.Optional?.Head.After);
        }
    }

    [MorphantMapper]
    public partial class TestMapper : Family<Derived>
    {
        protected override void Configure(MapperBuilder builder)
        {
            base.Configure(builder);
            builder.Map<Box<Derived>, Destination>().IncludeBase<Box<Derived>, Destination>();
            builder.Map<Envelope<Derived>, Destination>().IncludeBase<Envelope<Derived>, Destination>();
        }
    }
}
