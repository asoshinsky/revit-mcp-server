import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { readFileSync } from "fs";
import { withRevitConnection } from "../utils/ConnectionManager.js";
import { rawToolError } from "../utils/compactTool.js";
import { errorMessage } from "../utils/errorUtils.js";
import { field, viewIdParam } from "../utils/extendedTool.js";

export function registerExportViewImageTool(server: McpServer) {
  server.tool(
    "export_view_image",
    "Export a view or sheet as a PNG and return the picture so Claude can see it (use after drawing or editing to check the result). " +
      "pixelSize 400-4000 (default 1600; smaller is cheaper). The file is also kept on disk (path in the reply).",
    {
      viewId: viewIdParam,
      pixelSize: z.number().optional(),
      folder: z.string().optional().describe("Folder to save in (default: %TEMP%\\revit-mcp-images)"),
      returnImage: z.boolean().optional().describe("Return the image itself (default true)"),
    },
    async (args) => {
      try {
        const response: any = await withRevitConnection(async (revitClient) => {
          return await revitClient.sendCommand("export_view_image", args);
        }, 120000);

        const ok = field(response, "success");
        const message = field(response, "message") ?? "";
        const data = field(response, "response") ?? {};
        const path: string | undefined = data?.path;

        if (!ok || !path) {
          return rawToolError("export_view_image", message || JSON.stringify(response));
        }

        const content: any[] = [{ type: "text", text: JSON.stringify({ message, ...data }) }];
        if (args.returnImage !== false) {
          const b64 = readFileSync(path).toString("base64");
          content.push({ type: "image", data: b64, mimeType: "image/png" });
        }
        return { content };
      } catch (error) {
        return rawToolError("export_view_image", `export_view_image failed: ${errorMessage(error)}`);
      }
    }
  );
}
