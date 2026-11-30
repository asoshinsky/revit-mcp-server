import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool } from "../utils/extendedTool.js";

export function registerRunRevitCommandTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "run_revit_command",
    "Start any built-in Revit command as if its ribbon button were clicked (e.g. Linework, AcquireCoordinates, RadialDimension, ThinLines, VisibilityOrGraphics). " +
      "Use for things the API can't do directly; the user finishes clicks/dialogs. action list (search) shows command names.",
    {
      action: z.enum(["run", "list"]).optional(),
      command: z.string().optional(),
      search: z.string().optional(),
    }
  );
}
