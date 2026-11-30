import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { z } from "zod";
import { withRevitConnection } from "./ConnectionManager.js";
import { rawToolResponse, rawToolError } from "./compactTool.js";
import { errorMessage } from "./errorUtils.js";

/** Shared zod shapes for the extended tools. All lengths are millimetres. */
export const pointMm = z
  .object({
    x: z.number().describe("X in mm"),
    y: z.number().describe("Y in mm"),
    z: z.number().optional().describe("Z in mm (optional; plans use the view's level)"),
  })
  .describe("Point in project coordinates, millimetres");

export const viewIdParam = z
  .number()
  .optional()
  .describe("View ID (default: the active view)");

/**
 * Registers a tool that forwards its arguments unchanged to a Revit command of the same name.
 */
export function registerPassThroughTool(
  server: McpServer,
  name: string,
  description: string,
  shape: z.ZodRawShape,
  timeoutMs = 120000
) {
  server.tool(name, description, shape, async (args) => {
    try {
      const response = await withRevitConnection(async (revitClient) => {
        return await revitClient.sendCommand(name, args);
      }, timeoutMs);
      return rawToolResponse(name, response);
    } catch (error) {
      return rawToolError(name, `${name} failed: ${errorMessage(error)}`);
    }
  });
}

/** Read a field from a Revit AIResult regardless of property casing. */
export function field(obj: any, key: string): any {
  if (!obj || typeof obj !== "object") return undefined;
  const pascal = key.charAt(0).toUpperCase() + key.slice(1);
  const camel = key.charAt(0).toLowerCase() + key.slice(1);
  return obj[pascal] ?? obj[camel];
}
