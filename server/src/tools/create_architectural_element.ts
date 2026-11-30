import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm, viewIdParam } from "../utils/extendedTool.js";

export function registerCreateArchitecturalElementTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "create_architectural_element",
    "Create elements the basic tools don't cover. element: reference_plane (start, end, name), wall_sweep / wall_reveal (hostId wall, typeId, distance, measuredFrom base|top, side exterior|interior, vertical, offset), " +
      "slab_edge / fascia / gutter (hostId floor or roof; all outer horizontal edges, or nearPoint for one edge), roof_by_extrusion (profile points in a vertical plane, levelId/levelName, extrusionStart, extrusionEnd mm, typeId), " +
      "wall_foundation (hostIds walls), railing (hostId stair/ramp, or path points + level), area (in an area plan: point or points, tag), " +
      "stair (baseLevel, topLevel, runs [{start,end,z}] walking-line per run, width; landings auto between runs), toposolid (points with z, level, typeId). " +
      "list_types (forElement) shows type ids. Lengths in mm.",
    {
      element: z.enum(["list_types", "reference_plane", "wall_sweep", "wall_reveal", "slab_edge", "fascia", "gutter", "roof_by_extrusion", "wall_foundation", "railing", "area", "stair", "toposolid"]),
      forElement: z.string().optional(),
      viewId: viewIdParam,
      typeId: z.number().optional(),
      hostId: z.number().optional(),
      hostIds: z.array(z.number()).optional(),
      name: z.string().optional(),
      start: pointMm.optional(),
      end: pointMm.optional(),
      cutVector: pointMm.optional(),
      distance: z.number().optional(),
      measuredFrom: z.enum(["base", "top"]).optional(),
      side: z.enum(["exterior", "interior"]).optional(),
      vertical: z.boolean().optional(),
      offset: z.number().optional(),
      nearPoint: pointMm.optional(),
      edges: z.enum(["outer_top", "nearest"]).optional(),
      profile: z.array(pointMm).optional(),
      extrusionStart: z.number().optional(),
      extrusionEnd: z.number().optional(),
      levelId: z.number().optional(),
      levelName: z.string().optional(),
      path: z.array(pointMm).optional(),
      position: z.enum(["treads", "stringer"]).optional(),
      point: pointMm.optional(),
      points: z.array(pointMm).optional(),
      tag: z.boolean().optional(),
      baseLevelId: z.number().optional(),
      baseLevelName: z.string().optional(),
      topLevelId: z.number().optional(),
      topLevelName: z.string().optional(),
      runs: z.array(z.object({ start: pointMm, end: pointMm, z: z.number().optional() })).optional(),
      width: z.number().optional(),
    }
  );
}
