import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool } from "../utils/extendedTool.js";

export function registerManageDocumentsTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "manage_documents",
    "Open documents: list, save, save_as (path, overwrite, asCentral), open (path; background by default, activate:true to show it; detach), close (non-active only, save), " +
      "copy_elements (sourceDocument, targetDocument titles; elementIds from the source or typeNames) to transfer types, drafting views, details between projects. " +
      "Document defaults to the active one. Paths are on the Revit computer.",
    {
      action: z.enum(["list", "save", "save_as", "open", "close", "copy_elements"]).optional(),
      document: z.string().optional(),
      path: z.string().optional(),
      overwrite: z.boolean().optional(),
      asCentral: z.boolean().optional(),
      activate: z.boolean().optional(),
      detach: z.boolean().optional(),
      save: z.boolean().optional(),
      sourceDocument: z.string().optional(),
      targetDocument: z.string().optional(),
      elementIds: z.array(z.number()).optional(),
      typeNames: z.array(z.string()).optional(),
    },
    310000
  );
}
