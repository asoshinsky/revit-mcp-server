import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool } from "../utils/extendedTool.js";

export function registerCollaborateTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "collaborate",
    "Worksharing: status, sync (comment, relinquish default true, compact), reload_latest, relinquish, ownership (elementIds: who owns/borrowed, created, last changed), checkout (borrow elementIds). " +
      "Always confirm with the user before sync.",
    {
      action: z.enum(["status", "sync", "reload_latest", "relinquish", "ownership", "checkout"]).optional(),
      comment: z.string().optional(),
      relinquish: z.boolean().optional(),
      compact: z.boolean().optional(),
      elementIds: z.array(z.number()).optional(),
    },
    620000
  );
}
