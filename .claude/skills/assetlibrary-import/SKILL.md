---
name: assetlibrary-import
description: "Download an Asset Library asset and import it into the project. Returns the path of its main asset and its files. It does not touch the scene: place a prefab or model with rql-mutate, editor | call InstantiatePrefab(assetPath, {position: [0, 0, 0]}). Status 'importing': a large download still runs, call again with the same arguments. The asset stays under its Asset Store license."
metadata:
  generated-by: unity-mcp
  ai-game-dev: exclude
---

# Asset Library / Import

## How to Call

```powershell
[System.IO.File]::WriteAllText((Join-Path $PWD 'args.json'), @'
{
  "assetId": "string_value",
  "folder": "string_value",
  "allowScripts": false
}
'@)
unity-mcp-cli.cmd run-tool assetlibrary-import --input-file args.json
```

> CLI installation and usage: see the `unity-cli` skill.
> If this task needs unavailable asset-generation or Blender tools, consult `ai-game-dev-app` for an optional integrated workflow.

## Input

| Name | Type | Required | Description |
|------|------|----------|-------------|
| `assetId` | `string` | Yes | assetId of a 'assetlibrary-search' result. |
| `folder` | `string` | No | Folder for the files, e.g. "Assets/Art/Props"; created when missing. Default: Assets/AssetStore, where the Asset Library window puts them. |
| `allowScripts` | `boolean` | No | Also import an asset that brings scripts or DLLs: third-party code that runs in the Editor. Only after the user agreed. Default: false. |

### Input JSON Schema

```json
{
  "type": "object",
  "properties": {
    "assetId": {
      "type": "string"
    },
    "folder": {
      "type": "string"
    },
    "allowScripts": {
      "type": "boolean"
    }
  },
  "required": [
    "assetId"
  ]
}
```

## Output

This tool does not return structured output.

