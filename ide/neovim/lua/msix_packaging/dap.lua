local project = require("msix_packaging.project")
local tasks = require("msix_packaging.tasks")

local M = {}

function M.build_dap_configuration(opts)
  opts = opts or {}
  local proj = opts.project or project.find_project() or "${workspaceFolder}/MyPackage.msbuildproj"
  local config = opts.configuration or "Debug"
  local deploy_mode = opts.deploy_mode or "layout"
  local process_name = opts.process_name or "MyApp.exe"

  return {
    type = opts.adapter or "coreclr",
    name = opts.name or ("MSIX: Deploy & Attach (" .. process_name .. ")"),
    request = "attach",
    processId = function()
      local deploy_props = {
        MsixDeployOnBuild = "true",
        MsixDeployMode = deploy_mode,
      }
      if opts.application_id then
        deploy_props.MsixLaunchApplicationId = opts.application_id
      end
      local deploy_cmd = tasks.build_msbuild_cmd(proj, "Deploy;LaunchMsix", {
        configuration = config,
        properties = deploy_props,
      })
      vim.fn.system(deploy_cmd)
      local ok, utils = pcall(require, "dap.utils")
      if ok and utils and type(utils.pick_process) == "function" then
        return utils.pick_process({ filter = process_name })
      end
      return nil
    end,
  }
end

function M.setup_dap(opts)
  local ok, dap = pcall(require, "dap")
  if not ok or not dap then
    return false
  end
  dap.configurations.cs = dap.configurations.cs or {}
  table.insert(dap.configurations.cs, M.build_dap_configuration(opts))
  return true
end

return M
