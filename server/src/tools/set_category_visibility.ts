import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, viewIdParam } from "../utils/extendedTool.js";

export function registerSetCategoryVisibilityTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "set_category_visibility",
    "Visibility/Graphics categories: hide or show categories and subcategories ('Doors:Swing', 'Furniture') in views or view templates, or list_hidden. " +
      "If a view's V/G is controlled by a template, pass applyToTemplate:true to change the template instead.",
    {
      action: z.enum(["set", "list_hidden"]).optional(),
      viewId: viewIdParam,
      viewIds: z.array(z.number()).optional().describe("Several views or view templates"),
      categories: z.array(z.string()).optional(),
      visible: z.boolean().optional().describe("false = hide (default), true = show"),
      applyToTemplate: z.boolean().optional(),
    }
  );
}
