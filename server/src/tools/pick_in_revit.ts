import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool } from "../utils/extendedTool.js";

export function registerPickInRevitTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "pick_in_revit",
    "Ask the user to click in Revit and return what they picked: element, elements, point (with snaps), points (until Esc), face, edge, box, or current_selection. " +
      "Shows 'prompt' in Revit's status bar and waits up to 3 minutes; tell the user in chat what to click before calling. Optional categories filter for element picks.",
    {
      mode: z.enum(["element", "elements", "point", "points", "face", "edge", "box", "current_selection"]).optional(),
      prompt: z.string().optional(),
      categories: z.array(z.string()).optional(),
      maxPoints: z.number().optional(),
    },
    200000
  );
}
