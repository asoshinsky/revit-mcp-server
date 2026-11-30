import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm, viewIdParam } from "../utils/extendedTool.js";

export function registerCreateSpotDimensionTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "create_spot_dimension",
    "Place a spot elevation or spot coordinate on an element (floor/roof/ceiling top faces in plans, or the face nearest 'point'). " +
      "Optional bendOffset/endOffset vectors in mm for the leader, hasLeader, typeId of the spot dimension type.",
    {
      viewId: viewIdParam,
      elementId: z.number(),
      point: pointMm.optional().describe("Point on/near the face to dimension (mm)"),
      kind: z.enum(["elevation", "coordinate"]).optional(),
      hasLeader: z.boolean().optional(),
      bendOffset: pointMm.optional(),
      endOffset: pointMm.optional(),
      typeId: z.number().optional(),
    }
  );
}
