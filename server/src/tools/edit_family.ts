import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool } from "../utils/extendedTool.js";

export function registerEditFamilyTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "edit_family",
    "Edit a loaded (non in-place) family without opening the editor, then reload it into the project. action read: parameters (formulas, instance/type) and every type's values. " +
      "action modify, applied in this order: add_parameters [{name,type length|area|volume|angle|number|integer|text|yesno|material|url, group dimensions|constraints|materials|identity|text|construction|graphics|visibility|data, isInstance}], " +
      "add_types [names], rename_types {old:new}, set_formulas {param: formula or ''}, set_values {TypeName or '*': {param: value}} (lengths mm, angles deg, materials by name), delete_types [names].",
    {
      familyId: z.number().optional().describe("Family, family type or instance id"),
      familyName: z.string().optional(),
      action: z.enum(["read", "modify"]).optional(),
      add_parameters: z.array(z.object({ name: z.string(), type: z.string().optional(), group: z.string().optional(), isInstance: z.boolean().optional() })).optional(),
      add_types: z.array(z.string()).optional(),
      rename_types: z.record(z.string()).optional(),
      set_formulas: z.record(z.string()).optional(),
      set_values: z.record(z.record(z.any())).optional(),
      delete_types: z.array(z.string()).optional(),
    },
    310000
  );
}
