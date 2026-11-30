import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool } from "../utils/extendedTool.js";

export function registerManageObjectStylesTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "manage_object_styles",
    "Object Styles: list (categoryType model|annotation, or specific categories) with projection/cut line weights, colour, pattern, material and subcategories; " +
      "set (category e.g. 'Walls' or 'Doors:Frame/Mullion', projectionWeight, cutWeight, color '#RRGGBB', pattern, material); create_subcategory (category, name + same settings).",
    {
      action: z.enum(["list", "set", "create_subcategory"]).optional(),
      categoryType: z.enum(["model", "annotation"]).optional(),
      categories: z.array(z.string()).optional(),
      category: z.string().optional(),
      name: z.string().optional(),
      projectionWeight: z.number().int().optional(),
      cutWeight: z.number().int().optional(),
      color: z.string().optional(),
      pattern: z.string().optional(),
      material: z.string().optional(),
    }
  );
}
