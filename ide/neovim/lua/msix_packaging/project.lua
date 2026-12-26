local M = {}

M.CATEGORIES = {
  { name = "Package", display = "Package Identity" },
  { name = "Publishing", display = "Publishing" },
  { name = "Deployment", display = "Deployment" },
  { name = "Signing", display = "Signing" },
  { name = "Bundle", display = "Bundle" },
  { name = "Distribution", display = "Distribution" },
  { name = "Resources", display = "Resources" },
}

M.PROPERTIES = {
  { name = "MsixFileName", category = "Package", type = "string", persistence = "ProjectFile" },
  { name = "MsixPackageVersion", category = "Package", type = "string", persistence = "ProjectFile" },
  { name = "MsixAutoDeriveVersion", category = "Package", type = "bool", persistence = "ProjectFile" },
  { name = "MsixAutoIncrementRevision", category = "Package", type = "bool", persistence = "ProjectFile" },
  { name = "MsixUncompressed", category = "Package", type = "bool", persistence = "ProjectFile" },
  { name = "MsixTargetArchitecture", category = "Package", type = "enum", persistence = "ProjectFile", values = { "", "x64", "x86", "arm64", "neutral" } },
  { name = "MsixRuntimeIdentifier", category = "Publishing", type = "string", persistence = "ProjectFile" },
  { name = "MsixSelfContained", category = "Publishing", type = "bool", persistence = "ProjectFile" },
  { name = "MsixPublishReadyToRun", category = "Publishing", type = "bool", persistence = "ProjectFile" },
  { name = "MsixPublishTrimmed", category = "Publishing", type = "bool", persistence = "ProjectFile" },
  { name = "MsixPublishAot", category = "Publishing", type = "bool", persistence = "ProjectFile" },
  { name = "MsixPublishSingleFile", category = "Publishing", type = "bool", persistence = "ProjectFile" },
  { name = "MsixDeployOnBuild", category = "Deployment", type = "bool", persistence = "UserFile" },
  { name = "MsixAutoDeployInVS", category = "Deployment", type = "bool", persistence = "UserFile" },
  { name = "MsixDeployMode", category = "Deployment", type = "enum", persistence = "UserFile", values = { "layout", "msix" } },
  { name = "MsixSparsePackageEnabled", category = "Deployment", type = "bool", persistence = "ProjectFile" },
  { name = "MsixExternalLocation", category = "Deployment", type = "string", persistence = "ProjectFile" },
  { name = "MsixLaunchApplicationId", category = "Deployment", type = "string", persistence = "UserFile" },
  { name = "MsixSigningEnabled", category = "Signing", type = "bool", persistence = "ProjectFile" },
  { name = "MsixCertificateThumbprint", category = "Signing", type = "string", persistence = "ProjectFile" },
  { name = "MsixCertificatePath", category = "Signing", type = "string", persistence = "ProjectFile" },
  { name = "MsixGenerateTestCertificate", category = "Signing", type = "bool", persistence = "UserFile" },
  { name = "MsixValidateSigningCertificate", category = "Signing", type = "bool", persistence = "ProjectFile" },
  { name = "MsixTimestampUrl", category = "Signing", type = "string", persistence = "ProjectFile" },
  { name = "MsixBundleEnabled", category = "Bundle", type = "bool", persistence = "ProjectFile" },
  { name = "MsixBundlePlatforms", category = "Bundle", type = "string", persistence = "ProjectFile" },
  { name = "MsixStoreUploadEnabled", category = "Bundle", type = "bool", persistence = "ProjectFile" },
  { name = "MsixSymbolPackageEnabled", category = "Distribution", type = "bool", persistence = "ProjectFile" },
  { name = "MsixAppInstallerEnabled", category = "Distribution", type = "bool", persistence = "ProjectFile" },
  { name = "MsixAppInstallerUri", category = "Distribution", type = "string", persistence = "ProjectFile" },
  { name = "MsixResourceIndexEnabled", category = "Resources", type = "enum", persistence = "ProjectFile", values = { "auto", "true", "false" } },
  { name = "MsixPriDefaultLanguage", category = "Resources", type = "string", persistence = "ProjectFile" },
}

local function read_file(path)
  local f = io.open(path, "r")
  if not f then
    return nil
  end
  local data = f:read("*a")
  f:close()
  return data
end

local function write_file(path, content)
  local f = assert(io.open(path, "w"), "Unable to write file: " .. path)
  f:write(content)
  f:close()
end

function M.is_msix_project_xml(xml)
  return type(xml) == "string" and xml:find("Shmuelie.MSBuild.MsixPackaging", 1, true) ~= nil
end

function M.find_project(start_dir)
  local dir = start_dir or (vim and vim.fn and vim.fn.getcwd() or ".")
  if vim and vim.fn then
    local matches = vim.fn.glob(dir .. "/**/*.msbuildproj", true, true)
    if type(matches) == "table" then
      for _, p in ipairs(matches) do
        local xml = read_file(p)
        if M.is_msix_project_xml(xml) then
          return p
        end
      end
    end
  end
  return nil
end

function M.read_property(xml, name)
  if type(xml) ~= "string" then
    return nil
  end
  local pattern = "<" .. name .. "[^>]*>([^<]*)</" .. name .. ">"
  local value = xml:match(pattern)
  if value then
    return (value:gsub("^%s+", ""):gsub("%s+$", ""))
  end
  return nil
end

function M.set_property_in_xml(xml, name, value)
  local content = xml or "<Project>\n</Project>\n"
  local trimmed = value and value:gsub("^%s+", ""):gsub("%s+$", "") or ""
  local tag_pattern = "[ \t]*<" .. name .. "[^>]*>[^<]*</" .. name .. ">[ \t]*\r?\n?"

  if trimmed == "" then
    return (content:gsub(tag_pattern, ""))
  end

  local replacement = "    <" .. name .. ">" .. trimmed .. "</" .. name .. ">\n"
  if content:find("<" .. name .. "[^>]*>[^<]*</" .. name .. ">") then
    return (content:gsub(tag_pattern, replacement, 1))
  end

  local close_pg = content:find("</PropertyGroup>", 1, true)
  if close_pg then
    return content:sub(1, close_pg - 1) .. replacement .. "  " .. content:sub(close_pg)
  end

  local close_proj = content:find("</Project>", 1, true)
  local block = "  <PropertyGroup>\n" .. replacement .. "  </PropertyGroup>\n"
  if close_proj then
    return content:sub(1, close_proj - 1) .. block .. content:sub(close_proj)
  end

  return "<Project>\n" .. block .. "</Project>\n"
end

function M.get_property_spec(name)
  for _, spec in ipairs(M.PROPERTIES) do
    if spec.name == name then
      return spec
    end
  end
  return nil
end

function M.load_properties(project_path)
  local proj_xml = read_file(project_path) or ""
  local user_xml = read_file(project_path .. ".user") or ""
  local result = {}
  for _, spec in ipairs(M.PROPERTIES) do
    local val = M.read_property(user_xml, spec.name) or M.read_property(proj_xml, spec.name)
    if val ~= nil then
      result[spec.name] = val
    end
  end
  return result
end

function M.save_property(project_path, name, value)
  local spec = M.get_property_spec(name)
  local target_path = (spec and spec.persistence == "UserFile") and (project_path .. ".user") or project_path
  local existing = read_file(target_path) or "<Project>\n</Project>\n"
  local updated = M.set_property_in_xml(existing, name, value)
  write_file(target_path, updated)
  return target_path
end

function M.open_property_picker(project_path)
  local proj = project_path or M.find_project()
  if not proj then
    vim.notify("No Shmuelie.MSBuild.MsixPackaging .msbuildproj found.", vim.log.levels.WARN)
    return
  end

  local current = M.load_properties(proj)
  vim.ui.select(M.PROPERTIES, {
    prompt = "MSIX Property (" .. vim.fn.fnamemodify(proj, ":t") .. "):",
    format_item = function(spec)
      local val = current[spec.name] or "(unset)"
      return string.format("[%s] %s = %s (%s)", spec.category, spec.name, val, spec.persistence)
    end,
  }, function(spec)
    if not spec then
      return
    end
    if spec.type == "bool" or spec.type == "enum" then
      local choices = spec.type == "bool" and { "true", "false", "" } or spec.values
      vim.ui.select(choices, { prompt = spec.name .. ":" }, function(choice)
        if choice ~= nil then
          local saved = M.save_property(proj, spec.name, choice)
          vim.notify("Updated " .. spec.name .. " in " .. vim.fn.fnamemodify(saved, ":t"))
        end
      end)
    else
      vim.ui.input({ prompt = spec.name .. ": ", default = current[spec.name] or "" }, function(input)
        if input ~= nil then
          local saved = M.save_property(proj, spec.name, input)
          vim.notify("Updated " .. spec.name .. " in " .. vim.fn.fnamemodify(saved, ":t"))
        end
      end)
    end
  end)
end

return M
