import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm, viewIdParam } from "../utils/extendedTool.js";

export function registerInsertLinkTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "insert_link",
    "Insert tab: link_revit (path, placement origin|shared, relativePath), link_cad / import_cad (DWG/DXF path, placement origin|center|shared, currentViewOnly, colors preserve|black, unit), " +
      "image (path to PNG/JPG, viewId, location mm, widthMm). Paths are on the Revit computer. Existing links: manage_links.",
    {
      kind: z.enum(["link_revit", "link_cad", "import_cad", "image"]),
      path: z.string(),
      placement: z.enum(["origin", "center", "shared"]).optional(),
      relativePath: z.boolean().optional(),
      currentViewOnly: z.boolean().optional(),
      colors: z.enum(["preserve", "black"]).optional(),
      unit: z.string().optional(),
      viewId: viewIdParam,
      location: pointMm.optional(),
      widthMm: z.number().optional(),
    },
    310000
  );
}
