import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool } from "../utils/extendedTool.js";

export function registerPartsAssembliesTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "parts_assemblies",
    "create_parts (elementIds of layered walls/floors/roofs), create_assembly (elementIds, name), assembly_views (assemblyId: front/top/left sections, 3D, parts list and a sheet).",
    {
      action: z.enum(["create_parts", "create_assembly", "assembly_views"]),
      elementIds: z.array(z.number()).optional(),
      name: z.string().optional(),
      assemblyId: z.number().optional(),
    }
  );
}
