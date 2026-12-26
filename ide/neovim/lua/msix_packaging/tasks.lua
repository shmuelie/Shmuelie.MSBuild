local project = require("msix_packaging.project")

local M = {}

M.ERRORFORMAT = "%f(%l\\,%c): %trror %m,%f(%l\\,%c): %tarning %m"

M.TARGETS = {
  { name = "Build", command = "MsixBuild", display = "Build MSIX" },
  { name = "Deploy", command = "MsixDeploy", display = "Deploy MSIX" },
  { name = "RegisterMsixLayout", command = "MsixRegisterLayout", display = "Register Layout" },
  { name = "InstallMsix", command = "MsixInstall", display = "Install MSIX" },
  { name = "UninstallMsix", command = "MsixUninstall", display = "Uninstall MSIX" },
  { name = "LaunchMsix", command = "MsixLaunch", display = "Launch Packaged App" },
  { name = "BundleMsix", command = "MsixBundle", display = "Build Multi-Arch Bundle", properties = { MsixBundleEnabled = "true" } },
  { name = "Clean", command = "MsixClean", display = "Clean Layout" },
}

local diagnostic_ns = vim and vim.api and vim.api.nvim_create_namespace("msix_packaging_msbuild") or nil

function M.build_msbuild_cmd(project_path, target, opts)
  opts = opts or {}
  local config = opts.configuration or "Debug"
  local cmd = { "dotnet", "msbuild", project_path, "-nologo", "-v:minimal", "-p:Configuration=" .. config }
  if target and target ~= "Build" then
    table.insert(cmd, "-t:" .. target)
  end
  if type(opts.properties) == "table" then
    local keys = {}
    for k in pairs(opts.properties) do
      table.insert(keys, k)
    end
    table.sort(keys)
    for _, k in ipairs(keys) do
      table.insert(cmd, "-p:" .. k .. "=" .. tostring(opts.properties[k]))
    end
  end
  return cmd
end

function M.parse_diagnostics(lines)
  local items = {}
  for _, line in ipairs(lines or {}) do
    local file, lnum, col, sev, code, msg = line:match("^%s*([^%(]+)%((%d+),(%d+)%):%s+(%a+)%s+([A-Za-z]+%d+):%s+(.*)$")
    if file and lnum then
      msg = msg:gsub("%s+%[[^%]]+%]$", "")
      local is_err = sev:lower() == "error"
      table.insert(items, {
        filename = (file:gsub("^%s+", ""):gsub("%s+$", "")),
        lnum = tonumber(lnum),
        col = tonumber(col) or 1,
        type = is_err and "E" or "W",
        severity = is_err and (vim and vim.diagnostic and vim.diagnostic.severity.ERROR or 1)
          or (vim and vim.diagnostic and vim.diagnostic.severity.WARN or 2),
        code = code,
        text = code .. ": " .. msg,
        message = msg,
      })
    end
  end
  return items
end

function M.publish_diagnostics(items)
  if not vim then
    return
  end
  vim.fn.setqflist(items, "r")
  if diagnostic_ns and vim.diagnostic then
    vim.diagnostic.reset(diagnostic_ns)
    local by_buf = {}
    for _, item in ipairs(items) do
      local bufnr = vim.fn.bufnr(item.filename, false)
      if bufnr ~= -1 then
        by_buf[bufnr] = by_buf[bufnr] or {}
        table.insert(by_buf[bufnr], {
          lnum = math.max(0, item.lnum - 1),
          col = math.max(0, item.col - 1),
          severity = item.severity,
          code = item.code,
          source = "Shmuelie.MSBuild.MsixPackaging",
          message = item.message,
        })
      end
    end
    for bufnr, diags in pairs(by_buf) do
      vim.diagnostic.set(diagnostic_ns, bufnr, diags, {})
    end
  end
end

function M.run_target(target, opts)
  opts = opts or {}
  local proj = opts.project or project.find_project()
  if not proj then
    vim.notify("No Shmuelie.MSBuild.MsixPackaging .msbuildproj found.", vim.log.levels.WARN)
    return nil
  end

  local cmd = M.build_msbuild_cmd(proj, target, opts)
  vim.notify("Running: " .. table.concat(cmd, " "), vim.log.levels.INFO)

  return vim.system(cmd, { text = true }, function(res)
    vim.schedule(function()
      local out_lines = vim.split((res.stdout or "") .. "\n" .. (res.stderr or ""), "\r?\n")
      local diags = M.parse_diagnostics(out_lines)
      M.publish_diagnostics(diags)
      if res.code == 0 then
        vim.notify("MSIX target '" .. target .. "' succeeded.", vim.log.levels.INFO)
      else
        vim.notify("MSIX target '" .. target .. "' failed (" .. #diags .. " diagnostic(s)).", vim.log.levels.ERROR)
        if #diags > 0 then
          vim.cmd("copen")
        end
      end
    end)
  end)
end

function M.overseer_templates(project_path)
  local templates = {}
  for _, spec in ipairs(M.TARGETS) do
    table.insert(templates, {
      name = "MSIX: " .. spec.display,
      builder = function()
        local proj = project_path or project.find_project() or "Package.msbuildproj"
        local cmd = M.build_msbuild_cmd(proj, spec.name, { properties = spec.properties })
        return {
          cmd = { cmd[1] },
          args = vim.list_slice(cmd, 2),
          components = {
            { "on_output_quickfix", errorformat = M.ERRORFORMAT, open_on_match = true },
            "default",
          },
        }
      end,
    })
  end
  return templates
end

return M
