local M = {}

M.DEFAULT_SCHEMA_BASE = "https://shmuelie.github.io/Shmuelie.MSBuild/schemas"

local function trim_trailing_sep(p)
  return (p:gsub("[/\\]+$", ""))
end

local function is_http(uri)
  return uri:match("^https?://") ~= nil
end

function M.join_schema_ref(base, filename)
  local trimmed = trim_trailing_sep(base)
  if is_http(trimmed) then
    return trimmed .. "/" .. filename
  end
  local sep = trimmed:find("\\", 1, true) and "\\" or "/"
  return trimmed .. sep .. filename
end

function M.resolve_schema_base(opts)
  opts = opts or {}
  if type(opts.schema_dir) == "string" and opts.schema_dir ~= "" then
    return trim_trailing_sep(opts.schema_dir)
  end

  if vim and vim.fn then
    local cwd = vim.fn.getcwd()
    local local_schemas = M.join_schema_ref(
      M.join_schema_ref(M.join_schema_ref(cwd, "src"), "Shmuelie.MSBuild.MsixPackaging"),
      "schemas"
    )
    if vim.fn.isdirectory(local_schemas) == 1 then
      return local_schemas
    end

    local home = vim.fn.expand("~")
    local nuget_glob = M.join_schema_ref(
      M.join_schema_ref(
        M.join_schema_ref(home, ".nuget"),
        "packages"
      ),
      "shmuelie.msbuild.msixpackaging"
    )
    if vim.fn.isdirectory(nuget_glob) == 1 then
      local matches = vim.fn.glob(nuget_glob .. "/*/schemas", true, true)
      if type(matches) == "table" and #matches > 0 then
        table.sort(matches)
        return trim_trailing_sep(matches[#matches])
      end
    end
  end

  return M.DEFAULT_SCHEMA_BASE
end

function M.build_file_associations(schema_base)
  local base = schema_base or M.DEFAULT_SCHEMA_BASE
  return {
    {
      pattern = "**/AppxFragment.xml",
      systemId = M.join_schema_ref(base, "AppxFragment.xsd"),
    },
    {
      pattern = "**/*.appxfragment.xml",
      systemId = M.join_schema_ref(base, "AppxFragment.xsd"),
    },
    {
      pattern = "**/Package.base.appxmanifest",
      systemId = M.join_schema_ref(base, "PackageBaseAppxManifest.xsd"),
    },
    {
      pattern = "**/*.base.appxmanifest",
      systemId = M.join_schema_ref(base, "PackageBaseAppxManifest.xsd"),
    },
    {
      pattern = "**/*.msbuildproj",
      systemId = M.join_schema_ref(base, "MsixPackaging.Project.xsd"),
    },
  }
end

function M.build_lemminx_settings(schema_base)
  local base = schema_base or M.DEFAULT_SCHEMA_BASE
  return {
    xml = {
      catalogs = {
        M.join_schema_ref(base, "catalog.xml"),
      },
      fileAssociations = M.build_file_associations(base),
      validation = {
        enabled = true,
        schema = {
          enabled = "always",
        },
      },
    },
  }
end

function M.configure_lemminx(opts)
  opts = opts or {}
  local schema_base = M.resolve_schema_base(opts)
  local settings = M.build_lemminx_settings(schema_base)

  if vim and vim.lsp and type(vim.lsp.config) == "table" then
    local existing = vim.lsp.config.lemminx or {}
    local merged = vim.tbl_deep_extend("force", existing, {
      filetypes = { "xml", "xsd", "xsl", "xslt", "svg" },
      settings = settings,
    })
    vim.lsp.config("lemminx", merged)
    return settings
  end

  local ok, lspconfig = pcall(require, "lspconfig")
  if ok and lspconfig and lspconfig.lemminx then
    lspconfig.lemminx.setup(vim.tbl_deep_extend("force", opts.lemminx or {}, {
      settings = settings,
    }))
  end

  return settings
end

return M
