import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm } from "../utils/extendedTool.js";

export function registerModifyGeometryTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "modify_geometry",
    "Modify-tab operations. trim_extend_corner (elementId + otherElementId: two straight walls/lines/beams meet at a corner), extend_to_point (elementId, point), " +
      "set_endpoints (elementId, start, end), split (elementId, point on it), offset (elementIds, distance mm, +left/-right of direction, copy default true), " +
      "align (elementIds to targetPoint/targetElementId on axes 'x','y','z','xy'; positions only, no padlock), join / unjoin / switch_join (elementId + otherElementIds), " +
      "cut / uncut (elementId = host, otherElementIds = cutters/voids), wall_join (elementIds walls, wallEnd 0/1 (omit = both), mode allow|disallow|miter|butt|square_off), " +
      "flip (elementIds; doors/windows flip 'facing'|'hand'|'both', walls flip orientation), paint / remove_paint (elementId, material, faces all|top|bottom|side|+x|-x|+y|-y or nearPoint).",
    {
      action: z.enum(["trim_extend_corner", "extend_to_point", "set_endpoints", "split", "offset", "align", "join", "unjoin", "switch_join", "cut", "uncut", "wall_join", "flip", "paint", "remove_paint"]),
      elementId: z.number().optional(),
      otherElementId: z.number().optional(),
      elementIds: z.array(z.number()).optional(),
      otherElementIds: z.array(z.number()).optional(),
      point: pointMm.optional(),
      start: pointMm.optional(),
      end: pointMm.optional(),
      wallEnd: z.number().optional().describe("wall_join: 0 = start, 1 = end, omit for both"),
      distance: z.number().optional(),
      copy: z.boolean().optional(),
      targetPoint: pointMm.optional(),
      targetElementId: z.number().optional(),
      axes: z.string().optional(),
      mode: z.string().optional(),
      flip: z.enum(["facing", "hand", "both"]).optional(),
      material: z.string().optional(),
      faces: z.string().optional(),
      nearPoint: pointMm.optional(),
    }
  );
}
