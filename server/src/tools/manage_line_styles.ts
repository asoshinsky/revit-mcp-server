import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool } from "../utils/extendedTool.js";

export function registerManageLineStylesTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "manage_line_styles",
    "Line styles, line patterns and fill patterns. Actions: list (line styles with weight/colour/pattern), create / modify (name, weight 1-16, color '#RRGGBB', pattern name), " +
      "list_patterns, create_pattern (name + segments alternating dash/dot and space, lengths in mm), list_fill_patterns.",
    {
      action: z.enum(["list", "create", "modify", "list_patterns", "create_pattern", "list_fill_patterns"]).optional(),
      name: z.string().optional().describe("Line style or line pattern name"),
      weight: z.number().int().min(1).max(16).optional(),
      color: z.string().optional().describe("Hex colour '#RRGGBB'"),
      pattern: z.string().optional().describe("Line pattern name for the style ('Solid' for solid)"),
      segments: z
        .array(z.object({ type: z.enum(["dash", "dot", "space"]), lengthMm: z.number().optional() }))
        .optional()
        .describe("For create_pattern, e.g. [{type:'dash',lengthMm:6},{type:'space',lengthMm:3}]"),
    }
  );
}
