import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm } from "../utils/extendedTool.js";

export function registerCreateOpeningTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "create_opening",
    "Cut openings. kind 'wall': hostId + (min,max corner points) or (distanceAlongWall from wall start, width, height, sillHeight; mm). " +
      "kind 'host_face' / 'host_vertical': opening in a floor/roof/ceiling (hostId) from 'points' polygon or 'rectangle' {min,max}. " +
      "kind 'shaft': shaft between baseLevel and topLevel (id or name) from points/rectangle.",
    {
      kind: z.enum(["wall", "host_face", "host_vertical", "shaft"]),
      hostId: z.number().optional(),
      min: pointMm.optional(),
      max: pointMm.optional(),
      distanceAlongWall: z.number().optional(),
      width: z.number().optional(),
      height: z.number().optional(),
      sillHeight: z.number().optional(),
      points: z.array(pointMm).optional(),
      rectangle: z.object({ min: pointMm, max: pointMm }).optional(),
      baseLevelId: z.number().optional(),
      baseLevelName: z.string().optional(),
      topLevelId: z.number().optional(),
      topLevelName: z.string().optional(),
    }
  );
}
