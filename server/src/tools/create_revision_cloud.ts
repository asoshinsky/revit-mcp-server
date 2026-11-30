import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm, viewIdParam } from "../utils/extendedTool.js";

export function registerCreateRevisionCloudTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "create_revision_cloud",
    "Draw a revision cloud in a view or sheet, assigned to a revision (default: the latest; create one with create_revision). " +
      "Shape: rectangle {min,max}, points (3+ polygon corners), or aroundElementIds (cloud around those elements with marginMm, default 300).",
    {
      viewId: viewIdParam,
      revisionId: z.number().optional(),
      rectangle: z.object({ min: pointMm, max: pointMm }).optional(),
      points: z.array(pointMm).optional(),
      aroundElementIds: z.array(z.number()).optional(),
      marginMm: z.number().optional(),
    }
  );
}
