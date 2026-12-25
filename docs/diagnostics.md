# Compile-time diagnostics

[Documentation](README.md) → [Troubleshooting](README.md#troubleshooting) → Compiler diagnostics

Find the code from your build and open its link for the cause and fix.
The catalog shows the default severity for each generator or analyzer rule.

[Configure severity](#configure-severity) ·
[Removed IDs 0058–0060](#removed-diagnostics) ·
[MSBuild errors](build-diagnostics.md) ·
[Runtime exceptions](exceptions.md)

## Catalog

[0001–0018](#morph0001-to-morph0018) · [0019–0034](#morph0019-to-morph0034) · [0035–0051](#morph0035-to-morph0051) · [0052–0066](#morph0052-to-morph0066) · [0067–0076](#morph0067-to-morph0076)

### MORPH0001 to MORPH0018

| ID | Category | Default | Meaning |
|---|---|---:|---|
| [MORPH0001](diagnostics/MORPH0001.md) | Compatibility | Error | C# 9 or later is required |
| [MORPH0002](diagnostics/MORPH0002.md) | Compatibility | Error | Required runtime types are missing |
| [MORPH0003](diagnostics/MORPH0003.md) | Compatibility | Error | Runtime types are defined more than once |
| [MORPH0004](diagnostics/MORPH0004.md) | Compatibility | Error | Runtime and generator versions are incompatible |
| [MORPH0005](diagnostics/MORPH0005.md) | Declaration | Error | Mapper must derive from `TypeMapper` |
| [MORPH0006](diagnostics/MORPH0006.md) | Declaration | Error | Mapper must be `partial` |
| [MORPH0007](diagnostics/MORPH0007.md) | Declaration | Error | Containing type must be `partial` |
| [MORPH0008](diagnostics/MORPH0008.md) | Declaration | Error | Mapper or containing type is file-local |
| [MORPH0009](diagnostics/MORPH0009.md) | Declaration | Error | Mapper already implements the required `ITypeMapper` |
| [MORPH0010](diagnostics/MORPH0010.md) | Declaration | Error | Declared interface may conflict with a generated `ITypeMapper` |
| [MORPH0011](diagnostics/MORPH0011.md) | Registration | Error | Mapping type is inaccessible |
| [MORPH0012](diagnostics/MORPH0012.md) | Registration | Error | Top-level type parameter is unsupported |
| [MORPH0013](diagnostics/MORPH0013.md) | Registration | Error | Same pair is registered twice in one mapper |
| [MORPH0014](diagnostics/MORPH0014.md) | Registration | Error | Generic arguments can make two mapping pairs identical |
| [MORPH0015](diagnostics/MORPH0015.md) | Configuration | Error | Missing or unreadable `Configure` override |
| [MORPH0016](diagnostics/MORPH0016.md) | Configuration | Error | Source for `base.Configure` is unavailable |
| [MORPH0017](diagnostics/MORPH0017.md) | Configuration | Error | Cannot analyze `Configure` |
| [MORPH0018](diagnostics/MORPH0018.md) | Configuration | Error | Cannot analyze mapping configuration |

### MORPH0019 to MORPH0034

| ID | Category | Default | Meaning |
|---|---|---:|---|
| [MORPH0019](diagnostics/MORPH0019.md) | Composition | Error | Repeated destination method, `Members` or `Convert` |
| [MORPH0020](diagnostics/MORPH0020.md) | Composition | Error | `Convert` conflicts with destination or member rules |
| [MORPH0021](diagnostics/MORPH0021.md) | Settings | Error | Setting requires a supported compile-time constant |
| [MORPH0022](diagnostics/MORPH0022.md) | Settings | Error | Invalid MSBuild setting value |
| [MORPH0023](diagnostics/MORPH0023.md) | Settings | Error | Mapping setting is not applicable |
| [MORPH0024](diagnostics/MORPH0024.md) | Inheritance | Error | Repeated `base.Configure` call |
| [MORPH0025](diagnostics/MORPH0025.md) | Inheritance | Error | Repeated `IncludeBase` for the same pair |
| [MORPH0026](diagnostics/MORPH0026.md) | Inheritance | Error | `IncludeBase` mapping was not found |
| [MORPH0027](diagnostics/MORPH0027.md) | Inheritance | Error | `IncludeBase` types are incompatible |
| [MORPH0028](diagnostics/MORPH0028.md) | Inheritance | Error | Inherited callback loses access or changes binding |
| [MORPH0029](diagnostics/MORPH0029.md) | Callbacks | Error | `Construct`, `Resolve` or `Members` requires an inline lambda |
| [MORPH0030](diagnostics/MORPH0030.md) | Callbacks | Error | Callback expression is inaccessible or incompatible |
| [MORPH0031](diagnostics/MORPH0031.md) | Callbacks | Error | Unsupported statement in a declarative lambda |
| [MORPH0032](diagnostics/MORPH0032.md) | Callbacks | Error | Callback modifies `previous`, `result` or an alias |
| [MORPH0033](diagnostics/MORPH0033.md) | Callbacks | Error | Misplaced helper such as `Auto`, `Ignore` or `Map` |
| [MORPH0034](diagnostics/MORPH0034.md) | Declaration | Error | Mapper member conflicts with generated `Supports` |

### MORPH0035 to MORPH0051

| ID | Category | Default | Meaning |
|---|---|---:|---|
| [MORPH0035](diagnostics/MORPH0035.md) | Construction | Error | No way to create a missing destination |
| [MORPH0036](diagnostics/MORPH0036.md) | Construction | Error | `ConstructorSelection` cannot select one usable constructor |
| [MORPH0037](diagnostics/MORPH0037.md) | Construction | Error | Constructor parameter rule is invalid |
| [MORPH0038](diagnostics/MORPH0038.md) | Construction | Error | `Resolve` uses `previous` without a destination |
| [MORPH0039](diagnostics/MORPH0039.md) | Construction | Error | `Construct` or `Resolve` returns `null` or `default` when creation is required |
| [MORPH0040](diagnostics/MORPH0040.md) | Members | Error | Member rule is invalid |
| [MORPH0041](diagnostics/MORPH0041.md) | Members | Error | Required destination member is not initialized |
| [MORPH0042](diagnostics/MORPH0042.md) | Members | Error | Member rule cannot run during Create or Update |
| [MORPH0043](diagnostics/MORPH0043.md) | Members | Error | `Members` returns `null` or `default` |
| [MORPH0044](diagnostics/MORPH0044.md) | NestedMapping | Error | Nested mapping types cannot be determined |
| [MORPH0045](diagnostics/MORPH0045.md) | NestedMapping | Error | Nested mapping result is incompatible |
| [MORPH0046](diagnostics/MORPH0046.md) | NestedMapping | Error | Invalid destination for nested Update |
| [MORPH0047](diagnostics/MORPH0047.md) | MappingCompleteness | Warning | Source member is not used |
| [MORPH0048](diagnostics/MORPH0048.md) | MappingCompleteness | Warning | Destination member is not mapped |
| [MORPH0049](diagnostics/MORPH0049.md) | IncludeMembers | Error | Invalid or repeated `IncludeMembers` selector |
| [MORPH0050](diagnostics/MORPH0050.md) | IncludeMembers | Error | Two included objects expose the same member name |
| [MORPH0051](diagnostics/MORPH0051.md) | Flattening | Error | Multiple compatible nested paths match the same name |

### MORPH0052 to MORPH0066

| ID | Category | Default | Meaning |
|---|---|---:|---|
| [MORPH0052](diagnostics/MORPH0052.md) | Polymorphism | Error | `ForDerived` links the base type to itself |
| [MORPH0053](diagnostics/MORPH0053.md) | Polymorphism | Error | Repeated derived source type |
| [MORPH0054](diagnostics/MORPH0054.md) | Polymorphism | Error | Derived branch types are incompatible with the base pair |
| [MORPH0055](diagnostics/MORPH0055.md) | Polymorphism | Error | Derived branch type is inaccessible |
| [MORPH0056](diagnostics/MORPH0056.md) | Registration | Error | Conflicting tuple names, nested nullability or `dynamic` for one pair |
| [MORPH0057](diagnostics/MORPH0057.md) | Generator | Error | Unexpected generator failure |
| [MORPH0061](diagnostics/MORPH0061.md) | Polymorphism | Error | Generic arguments affect which branch is most specific |
| [MORPH0062](diagnostics/MORPH0062.md) | Construction | Error | `Construct` or `Resolve` returns an unsupported destination expression |
| [MORPH0063](diagnostics/MORPH0063.md) | Compatibility | Error | Library built against an incompatible Morphant version |
| [MORPH0064](diagnostics/MORPH0064.md) | Registration | Error | Open mapping pairs can make configuration calls ambiguous |
| [MORPH0065](diagnostics/MORPH0065.md) | Registration | Error | Friend assembly exposes extensions for the same pair |
| [MORPH0066](diagnostics/MORPH0066.md) | Settings | Error | Repeated setting on one mapper or mapping |

### MORPH0067 to MORPH0076

| ID | Category | Default | Meaning |
|---|---|---:|---|
| [MORPH0067](diagnostics/MORPH0067.md) | MappingCompleteness | Warning | Matching source member cannot be mapped by convention |
| [MORPH0068](diagnostics/MORPH0068.md) | Inheritance | Warning | Redeclared pair hides base configuration |
| [MORPH0069](diagnostics/MORPH0069.md) | NestedMapping | Warning | Nested mapping targets an unimplemented base template |
| [MORPH0070](diagnostics/MORPH0070.md) | NestedMapping | Error | Nested call requires a disabled operation |
| [MORPH0071](diagnostics/MORPH0071.md) | NestedMapping | Warning | Nested call may assign null to a non-nullable target |
| [MORPH0072](diagnostics/MORPH0072.md) | NestedMapping | Warning | Nested Update may skip creation-only values |
| [MORPH0073](diagnostics/MORPH0073.md) | Declaration | Error | Unmarked concrete mapper declares pairs or has no marked base |
| [MORPH0074](diagnostics/MORPH0074.md) | Configuration | Error | Configuration API called outside `Configure` |
| [MORPH0075](diagnostics/MORPH0075.md) | Usage | Warning | Update result discarded for a value type or null/default destination |
| [MORPH0076](diagnostics/MORPH0076.md) | Usage | Warning | Named tuple elements are out of order |

## Removed diagnostics

Published IDs stay reserved so existing suppressions and severity settings
keep their meaning. Morphant no longer reports the following rules.

| ID | Removed in | Former meaning |
|---|---|---|
| [MORPH0058](diagnostics/MORPH0058.md) | 0.6.0 | A mapper or reusable configuration base had an invalid self type. |
| [MORPH0059](diagnostics/MORPH0059.md) | 0.6.0 | A mapper or containing type was inaccessible to generated namespace-level code. |
| [MORPH0060](diagnostics/MORPH0060.md) | 0.6.0 | A reusable mapper-family parameter was absent from a declared mapping pair. |

## Configure severity

For example, suppress warnings about unused source members and treat
unmapped destination members as errors in `.editorconfig`.

```ini
[*.cs]
dotnet_diagnostic.MORPH0047.severity = none
dotnet_diagnostic.MORPH0048.severity = error
```

Supported severities include `none`, `silent`, `suggestion`, `warning` and
`error`. Suppressing a diagnostic leaves the mapping unchanged. An invalid
configuration remains invalid.

If Rider skips compilation after a change to `.editorconfig`, use
**Rebuild Solution** or run `dotnet build` to check the new severity.

Enable [unmapped member validation](settings/unmapped-member-validation.md)
in `Strict` mode to run both checks. The compiler cannot check DI
registrations. For missing or duplicate pairs, see [mapping lookup](runtime-dispatch.md#how-a-mapping-is-found).
