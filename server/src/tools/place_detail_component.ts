import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm, viewIdParam } from "../utils/extendedTool.js";

export function registerPlaceDetailComponentTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "place_detail_component",
    "List or place detail components and generic annotation symbols in a 2D view. action 'list' (optional search text) shows loaded types and whether they are line-based. " +
      "action 'place' needs typeId or familyName(+typeName), location (mm), optional rotation (degrees); give 'end' as well for line-based detail components.",
    {
      action: z.enum(["list", "place"]).optional(),
      search: z.string().optional(),
      viewId: viewIdParam,
      typeId: z.number().optional(),
      familyName: z.string().optional(),
      typeName: z.string().optional(),
      location: pointMm.optional(),
      end: pointMm.optional().describe("Second point for line-based detail components"),
      rotation: z.number().optional().describe("Degrees, anticlockwise"),
    }
  );
}
