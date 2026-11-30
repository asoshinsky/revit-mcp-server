import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, viewIdParam } from "../utils/extendedTool.js";

export function registerProjectSettingsTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "project_settings",
    "Project-level settings. get_units / set_units (spec length|area|volume|angle, unit as a UnitTypeId name e.g. Millimeters, Meters, SquareMeters, Degrees, accuracy); " +
      "set_project_info (values {parameter name: value}); list_global_parameters / set_global_parameter (name, type for new ones, value (mm for lengths) or formula, associate [{elementId, parameter}]); " +
      "get_location (base point, survey point, shared coordinates, true north); list_design_options (read-only); set_starting_view (viewId); reload_keynotes.",
    {
      action: z.enum(["get_units", "set_units", "set_project_info", "list_global_parameters", "set_global_parameter", "get_location", "list_design_options", "set_starting_view", "reload_keynotes"]),
      spec: z.enum(["length", "area", "volume", "angle"]).optional(),
      unit: z.string().optional(),
      accuracy: z.number().optional(),
      values: z.record(z.any()).optional(),
      name: z.string().optional(),
      type: z.enum(["length", "number", "integer", "text", "yesno", "area", "angle"]).optional(),
      value: z.any().optional(),
      formula: z.string().optional(),
      associate: z.array(z.object({ elementId: z.number(), parameter: z.string() })).optional(),
      viewId: viewIdParam,
    }
  );
}
