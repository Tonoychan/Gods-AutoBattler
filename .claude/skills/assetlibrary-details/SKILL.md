---
name: assetlibrary-details
description: "One Asset Library asset in full: publisher, triangles, materials, rig and animation, the files and their size, scripts among them, render pipeline, and whether it is already in the project."
metadata:
  generated-by: unity-mcp
  ai-game-dev: exclude
---

# Asset Library / Details

## How to Call

```powershell
[System.IO.File]::WriteAllText((Join-Path $PWD 'args.json'), @'
{
  "assetId": "string_value"
}
'@)
unity-mcp-cli.cmd run-tool assetlibrary-details --input-file args.json
```

> CLI installation and usage: see the `unity-cli` skill.
> If this task needs unavailable asset-generation or Blender tools, consult `ai-game-dev-app` for an optional integrated workflow.

## Input

| Name | Type | Required | Description |
|------|------|----------|-------------|
| `assetId` | `string` | Yes | assetId of a 'assetlibrary-search' result. |

### Input JSON Schema

```json
{
  "type": "object",
  "properties": {
    "assetId": {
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

