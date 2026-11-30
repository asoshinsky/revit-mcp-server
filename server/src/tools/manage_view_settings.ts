import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { registerPassThroughTool, pointMm, viewIdParam } from "../utils/extendedTool.js";

export function registerManageViewSettingsTool(server: McpServer) {
  registerPassThroughTool(
    server,
    "manage_view_settings",
    "callout (parentViewId, min, max, calloutType plan|detail, name, scale); camera (eye, target, perspective, name: perspective or isometric 3D view); " +
      "set (viewId/viewIds: scopeBoxId (0 to clear), phase, phaseFilter, detailLevel Coarse|Medium|Fine, visualStyle Wireframe|HLR|Shading|ShadingWithEdges|Realistic, " +
      "discipline, scale, underlayLevelId, removeTemplate); list_scope_boxes; list_phase_filters.",
    {
      action: z.enum(["callout", "camera", "set", "list_scope_boxes", "list_phase_filters"]),
      viewId: viewIdParam,
      viewIds: z.array(z.number()).optional(),
      parentViewId: z.number().optional(),
      min: pointMm.optional(),
      max: pointMm.optional(),
      calloutType: z.enum(["plan", "detail"]).optional(),
      name: z.string().optional(),
      scale: z.number().optional(),
      eye: pointMm.optional(),
      target: pointMm.optional(),
      perspective: z.boolean().optional(),
      open: z.boolean().optional(),
      scopeBoxId: z.number().optional(),
      phase: z.string().optional(),
      phaseFilter: z.string().optional(),
      detailLevel: z.string().optional(),
      visualStyle: z.string().optional(),
      discipline: z.enum(["architectural", "structural", "mechanical", "electrical", "plumbing", "coordination"]).optional(),
      underlayLevelId: z.number().optional(),
      removeTemplate: z.boolean().optional(),
    }
  );
}
