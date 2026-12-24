# Build diagnostics

[Documentation](README.md) → [Troubleshooting](README.md#troubleshooting) → Build diagnostics

`MORPHANTMSB` errors come from Morphant's MSBuild targets and
[Git snapshot task](generated-code.md#save-generated-code-to-git).
Check the setting or path in the message, fix it and rebuild.
C# pragmas and `.editorconfig` cannot suppress these errors.

For codes like `MORPH0047`, see [compile-time diagnostics](diagnostics.md).

| Code | Problem and fix |
|---|---|
| `MORPHANTMSB001` | **Unknown snapshot operation.** Remove direct calls to the task and use the package's imported targets. |
| `MORPHANTMSB002` | **Compiler file output disabled.** Remove any command-line or global override preventing `EmitCompilerGeneratedFiles` from becoming `true`. |
| `MORPHANTMSB003` | **Overlapping directories or generated path outside its directory.** Keep compiler output and snapshots in separate, non-nested directories. Check linked paths in the message. |
| `MORPHANTMSB004` | **Compiler output points to the project directory or an ancestor.** Set `CompilerGeneratedFilesOutputPath` to a dedicated directory or remove the override. |
| `MORPHANTMSB005` | **Unsafe or unrecognized snapshot directory.** Check [snapshot ownership](#snapshot-ownership) below. |
| `MORPHANTMSB006` | **Empty or invalid directory setting.** Supply one path valid on the current operating system. |
| `MORPHANTMSB007` | **Invalid directory name for the target framework.** Set `TargetFramework` to a framework such as `net10.0`. Keep paths out of this setting. |
| `MORPHANTMSB008` | **Invalid filenames or case-insensitive collisions.** Remove stale or manually added conflicting files and rebuild. If a clean build repeats the error, report the filenames. |
| `MORPHANTMSB015` | **File where a directory is required, or vice versa.** Move the conflicting item. If the message identifies an old-format `.morphant` file, remove that file. |
| `MORPHANTMSB016` | **Broken, cyclic or unsupported link.** Repair the link. At paths Morphant must update, use a regular file or directory. |
| `MORPHANTMSB020` | **Invalid snapshot detail.** Set `MorphantGitSnapshotDetail` to `Mappers` or `Full`. |
| `MORPHANTMSB022` | **Invalid snapshot switch.** Set `MorphantGitSnapshot` to `true` or `false`. Use an MSBuild `Condition` to enable it selectively. |
| `MORPHANTMSB999` | **I/O, permission or unexpected task failure.** Check paths, permissions and file locks. Rebuild with `-v:diagnostic` for exception details. If it persists, report the full error and Morphant version. |

## Snapshot ownership

Use a dedicated snapshot directory per project. It cannot be the project
directory, an ancestor or another project's snapshot directory.

- If the project record is missing or damaged, restore it from Git.
- If this project moved or changed name, remove only its snapshot's
  `.morphant` directory and rebuild to recreate the record.
