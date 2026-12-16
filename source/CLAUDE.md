# CLAUDE.md

The rules for this service are in AGENTS.md, shared with every coding agent:

@AGENTS.md

## Claude Code

<!--#if (HasEfCore && SourceGenerators) -->
- Skills in `.claude/skills/` cover the common changes: `add-feature-slice`, `add-endpoint`, `add-ef-migration` and
  `fix-analyzer-findings`.
<!--#elseif (HasEfCore) -->
- Skills in `.claude/skills/` cover the common changes: `add-feature-slice`, `add-endpoint` and `add-ef-migration`.
<!--#elseif (SourceGenerators) -->
- Skills in `.claude/skills/` cover the common changes: `add-feature-slice`, `add-endpoint` and
  `fix-analyzer-findings`.
<!--#else -->
- Skills in `.claude/skills/` cover the common changes: `add-feature-slice` and `add-endpoint`.
<!--#endif -->
- When the `factory` MCP server is connected (see `.mcp.json`), run its `verify_service` tool before saying a change
  is done.
