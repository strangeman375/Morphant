; Unshipped analyzer release

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
MORPH0063 | Morphant.Compatibility | Error | Incompatible Morphant library
MORPH0064 | Morphant.Registration | Error | Ambiguous open mapping extensions
MORPH0065 | Morphant.Registration | Error | Mapping extensions visible from a friend assembly
MORPH0066 | Morphant.Settings | Error | Repeated mapping setting
MORPH0067 | Morphant.MappingCompleteness | Warning | Convention cannot map a matching source member
MORPH0068 | Morphant.Inheritance | Warning | Mapping hides base configuration
MORPH0069 | Morphant.NestedMapping | Warning | Nested mapping refers to a base template
MORPH0070 | Morphant.NestedMapping | Error | Nested mapping operation is disabled
MORPH0071 | Morphant.NestedMapping | Warning | Nested mapping may assign null
MORPH0072 | Morphant.NestedMapping | Warning | Nested Update cannot apply creation values

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
MORPH0058 | Morphant.Declaration | Error | Mapper self type is invalid
MORPH0059 | Morphant.Declaration | Error | Mapper type is inaccessible to generated code
MORPH0060 | Morphant.Registration | Error | Mapper family parameter is absent from mapping
