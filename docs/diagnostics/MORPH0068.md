# MORPH0068: Mapping hides base configuration

[Documentation](../README.md) → [Compiler diagnostics](../diagnostics.md) → `MORPH0068`

## Cause

The mapper calls `base.Configure(builder)` and registers a pair already
configured by that base without including its rules. Local registration
replaces that configuration. A bare base registration has no rules to hide.

## Fix

Use [`IncludeBase<TSource, TDestination>()`](../api/include-base.md) for the
same pair to reuse its settings and rules. Local overrides take precedence.
Declare any required `ForDerived` links separately. If replacement is
intentional, suppress this warning at the local registration.
