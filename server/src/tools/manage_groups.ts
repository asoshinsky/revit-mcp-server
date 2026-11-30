import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm } from "../utils/extendedTool.js";

export function registerManageGroupsTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "manage_groups",
    "Model and detail groups. Actions: list (types, instance counts), members (groupId), create (elementIds, name), place (groupTypeId/groupTypeName, location mm, rotation), " +
      "ungroup (groupIds), swap_type (groupIds + groupTypeId), rename_type, duplicate_type (name), edit_single (groupId + addIds/removeIds; ONLY for a group type with one instance). " +
      "Limitation: the Revit API has no Edit Group mode, so a group type with several instances cannot have members added/removed for all copies.",
    {
      action: z
        .enum(["list", "members", "create", "place", "ungroup", "swap_type", "rename_type", "duplicate_type", "edit_single"])
        .optional(),
      groupId: z.number().optional().describe("A placed group instance"),
      groupIds: z.array(z.number()).optional(),
      groupTypeId: z.number().optional(),
      groupTypeName: z.string().optional(),
      elementIds: z.array(z.number()).optional(),
      name: z.string().optional(),
      location: pointMm.optional(),
      rotation: z.number().optional().describe("Degrees"),
      addIds: z.array(z.number()).optional(),
      removeIds: z.array(z.number()).optional(),
    }
  );
}
