import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm } from "../utils/extendedTool.js";

export function registerEditSketchTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "edit_sketch",
    "Read or change the sketch boundary of a floor, ceiling, footprint roof or other sketch-based element (like 'Edit Boundary'). " +
      "action get returns the loops; replace swaps the whole boundary for 'loops' (first = outer, others = holes); add_loop adds holes/extra loops. Points in mm.",
    {
      elementId: z.number(),
      action: z.enum(["get", "replace", "add_loop"]).optional(),
      loops: z.array(z.array(pointMm)).optional(),
    }
  );
}
