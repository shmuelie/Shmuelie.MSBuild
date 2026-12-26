-- Headless Neovim test suite for msix_packaging (#44)
vim.opt.runtimepath:prepend(vim.fn.getcwd())

local msix = require("msix_packaging")
local lsp = require("msix_packaging.lsp")
local snippets = require("msix_packaging.snippets")

local passed = 0

local function test(name, fn)
  local ok, err = pcall(fn)
  if not ok then
    io.stderr:write("FAIL: " .. name .. "\n" .. tostring(err) .. "\n")
    os.exit(1)
  end
  passed = passed + 1
  print("PASS: " .. name)
end

test("builds all 5 MSIX fileAssociations with custom schema_dir", function()
  local assocs = lsp.build_file_associations("/opt/msix/schemas")
  assert(#assocs == 5, "Expected 5 file associations")
  assert(assocs[1].pattern == "**/AppxFragment.xml")
  assert(assocs[1].systemId == "/opt/msix/schemas/AppxFragment.xsd")
  assert(assocs[5].pattern == "**/*.msbuildproj")
  assert(assocs[5].systemId == "/opt/msix/schemas/MsixPackaging.Project.xsd")
end)

test("builds LemMinX settings with catalog and validation", function()
  local settings = lsp.build_lemminx_settings("https://shmuelie.github.io/Shmuelie.MSBuild/schemas")
  assert(settings.xml.catalogs[1] == "https://shmuelie.github.io/Shmuelie.MSBuild/schemas/catalog.xml")
  assert(settings.xml.validation.enabled == true)
  assert(settings.xml.validation.schema.enabled == "always")
end)

test("resolves explicit schema_dir override", function()
  local resolved = lsp.resolve_schema_base({ schema_dir = "/custom/schemas/" })
  assert(resolved == "/custom/schemas", "Expected trimmed explicit schema_dir, got: " .. tostring(resolved))
end)

test("loads VS Code-format snippets with all core prefixes", function()
  local all = snippets.load_all()
  local seen = {}
  for _, entry in pairs(all) do
    seen[entry.prefix] = true
  end
  for _, expected in ipairs({ "msixproj", "msixmanifest", "appxfrag", "appxfrag-structured", "msixref", "msixcontent" }) do
    assert(seen[expected], "Missing snippet prefix: " .. expected)
  end
end)

test("setup registers xml filetypes and :Msix* commands", function()
  local result = msix.setup({
    schema_dir = "/opt/msix/schemas",
    load_snippets = false,
  })
  assert(result.settings ~= nil)
  assert(vim.filetype.match({ filename = "App.msbuildproj" }) == "xml")
  assert(vim.filetype.match({ filename = "App.msbuildproj.user" }) == "xml")
  assert(vim.filetype.match({ filename = "Package.base.appxmanifest" }) == "xml")
  assert(vim.fn.exists(":MsixBuild") == 2)
  assert(vim.fn.exists(":MsixDeploy") == 2)
  assert(vim.fn.exists(":MsixProperties") == 2)
end)

test("persists ProjectFile properties in .msbuildproj and UserFile properties in .user", function()
  local tmp = vim.fn.tempname()
  vim.fn.mkdir(tmp, "p")
  local proj_path = tmp .. "/Demo.msbuildproj"
  local f = assert(io.open(proj_path, "w"))
  f:write('<Project Sdk="Shmuelie.MSBuild.MsixPackaging/1.1.0">\n  <PropertyGroup>\n    <MsixFileName>Old</MsixFileName>\n  </PropertyGroup>\n</Project>\n')
  f:close()

  msix.project.save_property(proj_path, "MsixFileName", "NewName")
  msix.project.save_property(proj_path, "MsixDeployMode", "msix")

  local loaded = msix.project.load_properties(proj_path)
  assert(loaded.MsixFileName == "NewName")
  assert(loaded.MsixDeployMode == "msix")

  local user_file = assert(io.open(proj_path .. ".user", "r"))
  local user_xml = user_file:read("*a")
  user_file:close()
  assert(user_xml:find("<MsixDeployMode>msix</MsixDeployMode>", 1, true) ~= nil)

  vim.fn.delete(tmp, "rf")
end)

test("parses SHMX and MSBuild diagnostics into quickfix items", function()
  local diags = msix.tasks.parse_diagnostics({
    "  C:\\repo\\App\\AppxFragment.xml(3,5): error SHMX1009: Duplicate Application Id: 'App1' [C:\\repo\\Pkg.msbuildproj]",
    "  C:\\repo\\Pkg\\Package.base.appxmanifest(10,2): warning SHMX1011: Missing logo [C:\\repo\\Pkg.msbuildproj]",
  })
  assert(#diags == 2)
  assert(diags[1].code == "SHMX1009")
  assert(diags[1].lnum == 3)
  assert(diags[1].col == 5)
  assert(diags[1].type == "E")
  assert(diags[2].code == "SHMX1011")
  assert(diags[2].type == "W")
end)

test("builds overseer templates and nvim-dap configuration", function()
  local templates = msix.tasks.overseer_templates("Demo.msbuildproj")
  assert(#templates == 8)
  local dap_cfg = msix.dap.build_dap_configuration({
    project = "Demo.msbuildproj",
    process_name = "Demo.exe",
  })
  assert(dap_cfg.request == "attach")
  assert(type(dap_cfg.processId) == "function")
end)

print(string.format("All %d Neovim tests passed.", passed))
