---
name: assetlibrary-preview
description: The picture of an Asset Library asset, to judge how it looks before importing it. Nothing is added to the project.
metadata:
  generated-by: unity-mcp
  ai-game-dev: exclude
---

# Asset Library / Preview

## How to Call

```powershell
[System.IO.File]::WriteAllText((Join-Path $PWD 'args.json'), @'
{
  "assetId": "string_value",
  "view": "string_value"
}
'@)
unity-mcp-cli.cmd run-tool assetlibrary-preview --input-file args.json
```

> CLI installation and usage: see the `unity-cli` skill.
> If this task needs unavailable asset-generation or Blender tools, consult `ai-game-dev-app` for an optional integrated workflow.

## Input

| Name | Type | Required | Description |
|------|------|----------|-------------|
| `assetId` | `string` | Yes | assetId of a 'assetlibrary-search' result. |
| `view` | `string` | No | One of the asset's previews ('assetlibrary-details'), e.g. northeast, south. Default: its main picture. |

### Input JSON Schema

```json
{
  "type": "object",
  "properties": {
    "assetId": {
      "type": "string"
    },
    "view": {
      "type": "string"
    }
  },
  "required": [
    "assetId"
  ]
}
```

## Output

This tool does not return structured output.

