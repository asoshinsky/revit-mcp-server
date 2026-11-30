import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm, viewIdParam } from "../utils/extendedTool.js";

export function registerDrawLinesTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "draw_lines",
    "Draw 2D/3D linework in a view: detail lines (default), model lines, room separation, space separation or area boundary lines. " +
      "Shapes: straight segments {start,end}, 3-point arcs {start,end,mid}, centre arcs/circles {center,radius,startAngle,endAngle} (degrees; omit angles for a full circle), " +
      "a polyline {points,closed}, or a rectangle {min,max} / {origin,width,height}. Coordinates in mm, project coordinates; points are projected onto the view plane " +
      "(plans: the level; sections/elevations: the section plane, so give real X/Y/Z). Optional lineStyle by name (see manage_line_styles). " +
      "Tip: check the result with export_view_image.",
    {
      viewId: viewIdParam,
      lineType: z
        .enum(["detail", "model", "room_separation", "space_separation", "area_boundary"])
        .optional()
        .describe("Default 'detail'. area_boundary needs an area plan."),
      lineStyle: z.string().optional().describe("Line style name, e.g. '<Thin Lines>', 'Medium Lines', or a custom style"),
      workPlaneElevation: z.number().optional().describe("Model lines only: draw on a horizontal plane at this Z (mm) instead of the view plane"),
      segments: z
        .array(
          z.object({
            start: pointMm.optional(),
            end: pointMm.optional(),
            mid: pointMm.optional().describe("Point on the arc between start and end (makes a 3-point arc)"),
            center: pointMm.optional().describe("Centre for a circle/arc"),
            radius: z.number().optional().describe("Radius in mm (with center)"),
            startAngle: z.number().optional().describe("Degrees, measured from the view's right direction"),
            endAngle: z.number().optional().describe("Degrees"),
          })
        )
        .optional(),
      polyline: z
        .object({ points: z.array(pointMm), closed: z.boolean().optional() })
        .optional(),
      rectangle: z
        .object({
          min: pointMm.optional(),
          max: pointMm.optional(),
          origin: pointMm.optional(),
          width: z.number().optional(),
          height: z.number().optional(),
        })
        .optional(),
    }
  );
}
