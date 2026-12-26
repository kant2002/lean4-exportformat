# lean4-exportformat

Type definitions for the Lean 4 NDJSON export format.

- `export-schema.json`: JSON Schema (draft-07)
- `export-schema.fs`: F# types, with `ExportFile.read` to load an export from a stream and `ExportFile.readSeq` to read it lazily

## Export example

```
cd examples
lean -o AndSwap.olean AndSwap.lean
$env:LEAN_PATH = '.'
& "$(lean --print-prefix)\bin\leanexport.exe" AndSwap -- and_swap_demo > AndSwap.ndjson
Remove-Item AndSwap.olean
```

Print human readable version

```
dotnet fsi print-export.fsx examples\AndSwap.ndjson > examples\AndSwap.md
```

[Human readable export output](examples/AndSwap.txt)

Write the same text as a web page, where pointing at any part shows the JSON it comes from

```
dotnet fsi print-export.fsx examples\AndSwap.ndjson --html docs\index.html
```

## License

[MIT](LICENSE)
