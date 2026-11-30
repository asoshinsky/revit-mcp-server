import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool } from "../utils/extendedTool.js";

export function registerCreateAnnotationViewTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "create_annotation_view",
    "Create a drafting view, a legend, or an area plan, and open it. Legends: the Revit API can only duplicate an existing legend " +
      "(seedLegendId or the first legend found; copyContent to keep its content). Area plans need areaScheme (see viewType 'list_area_schemes') and levelId/levelName.",
    {
      viewType: z.enum(["drafting", "legend", "area_plan", "list_area_schemes"]).optional(),
      name: z.string().optional(),
      scale: z.number().optional().describe("e.g. 20 for 1:20"),
      seedLegendId: z.number().optional(),
      copyContent: z.boolean().optional(),
      areaScheme: z.string().optional(),
      levelId: z.number().optional(),
      levelName: z.string().optional(),
      open: z.boolean().optional().describe("Open the new view (default true)"),
    }
  );
}
