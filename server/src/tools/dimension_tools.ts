import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm, viewIdParam } from "../utils/extendedTool.js";

export function registerDimensionToolsTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "dimension_tools",
    "chain: one continuous dimension string along a line (start,end mm) through every grid / wall face / level it crosses (categories ['Grids','Walls','Levels'], wallFaces both|exterior|interior, typeId). " +
      "override_text: prefix, suffix, above, below, valueOverride on dimensionIds (segmentIndex for one segment of a chain). Radial/diameter: not in the 2024 API (use run_revit_command).",
    {
      action: z.enum(["chain", "override_text", "radial", "diameter"]).optional(),
      viewId: viewIdParam,
      start: pointMm.optional(),
      end: pointMm.optional(),
      categories: z.array(z.string()).optional(),
      wallFaces: z.enum(["both", "exterior", "interior"]).optional(),
      typeId: z.number().optional(),
      dimensionIds: z.array(z.number()).optional(),
      segmentIndex: z.number().optional(),
      prefix: z.string().optional(),
      suffix: z.string().optional(),
      above: z.string().optional(),
      below: z.string().optional(),
      valueOverride: z.string().optional(),
    }
  );
}
