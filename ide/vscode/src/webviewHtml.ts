import type { MsixPropertyMetadata, MsixSchemaMetadata } from './metadata';
import type { MsixProjectState } from './projectModel';

export function buildPropertyEditorHtml(
  state: MsixProjectState,
  metadata: MsixSchemaMetadata,
  nonce: string
): string {
  const projectName = state.projectPath.split(/[\\/]/).pop() ?? 'MSIX Packaging Project';
  const propertyPageProps = metadata.properties.filter((p) => p.inPropertyPage);

  const tabsHtml = metadata.categories
    .map((cat, index) => {
      const selected = index === 0 ? 'true' : 'false';
      const tabIndex = index === 0 ? '0' : '-1';
      return `<button type="button" role="tab" id="tab-${escapeAttr(cat.name)}" aria-selected="${selected}" aria-controls="panel-${escapeAttr(cat.name)}" tabindex="${tabIndex}" data-category="${escapeAttr(cat.name)}">${escapeHtml(cat.displayName)}</button>`;
    })
    .join('\n          ');

  const itemsTabSelected = 'false';
  const allTabsHtml = `${tabsHtml}\n          <button type="button" role="tab" id="tab-Items" aria-selected="${itemsTabSelected}" aria-controls="panel-Items" tabindex="-1" data-category="Items">References &amp; Content</button>`;

  const panelsHtml = metadata.categories
    .map((cat, index) => {
      const hidden = index === 0 ? '' : ' hidden';
      const props = propertyPageProps.filter((p) => p.category === cat.name);
      const fieldsHtml = props.map((prop) => renderPropertyField(prop, state.properties[prop.name])).join('\n');
      return `<section role="tabpanel" id="panel-${escapeAttr(cat.name)}" aria-labelledby="tab-${escapeAttr(cat.name)}" tabindex="0"${hidden}>
        <h2>${escapeHtml(cat.displayName)}</h2>
        <div class="field-grid">
          ${fieldsHtml}
        </div>
      </section>`;
    })
    .join('\n      ');

  const refRowsHtml = state.projectReferences
    .map((ref, idx) => renderProjectRefRow(ref.include, ref.layoutDir, ref.publishTarget ?? '', idx))
    .join('\n');

  const contentRowsHtml = state.msixContents
    .map((item, idx) => renderMsixContentRow(item.include, item.packagePath, idx))
    .join('\n');

  return `<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'nonce-${nonce}'; script-src 'nonce-${nonce}';" />
  <title>MSIX Packaging Properties — ${escapeHtml(projectName)}</title>
  <style nonce="${nonce}">
    :root {
      color-scheme: light dark;
    }
    body {
      font-family: var(--vscode-font-family, system-ui, sans-serif);
      font-size: var(--vscode-font-size, 13px);
      color: var(--vscode-foreground, #1f1f1f);
      background-color: var(--vscode-editor-background, #ffffff);
      margin: 0;
      padding: 16px 24px 32px;
      line-height: 1.5;
    }
    .skip-link {
      position: absolute;
      left: -9999px;
    }
    .skip-link:focus {
      position: static;
      display: inline-block;
      margin-bottom: 12px;
      padding: 6px 10px;
      background: var(--vscode-button-background, #005fb8);
      color: var(--vscode-button-foreground, #ffffff);
    }
    header {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
      border-bottom: 1px solid var(--vscode-panel-border, #cccccc);
      padding-bottom: 12px;
      margin-bottom: 16px;
    }
    h1 {
      font-size: 1.35rem;
      margin: 0;
    }
    .subtitle {
      margin: 4px 0 0;
      color: var(--vscode-descriptionForeground, #555555);
      font-size: 0.9rem;
    }
    .actions {
      display: flex;
      gap: 8px;
      flex-wrap: wrap;
    }
    button {
      font: inherit;
      padding: 6px 14px;
      border-radius: 3px;
      border: 1px solid var(--vscode-button-border, transparent);
      background: var(--vscode-button-background, #005fb8);
      color: var(--vscode-button-foreground, #ffffff);
      cursor: pointer;
    }
    button.secondary {
      background: var(--vscode-button-secondaryBackground, #e0e0e0);
      color: var(--vscode-button-secondaryForeground, #1f1f1f);
    }
    button:focus-visible, input:focus-visible, select:focus-visible, [tabindex="0"]:focus-visible {
      outline: 2px solid var(--vscode-focusBorder, #005fb8);
      outline-offset: 2px;
    }
    nav[aria-label="MSIX property categories"] {
      margin-bottom: 16px;
    }
    [role="tablist"] {
      display: flex;
      flex-wrap: wrap;
      gap: 4px;
      border-bottom: 1px solid var(--vscode-panel-border, #cccccc);
      padding-bottom: 8px;
    }
    [role="tab"] {
      background: transparent;
      color: var(--vscode-foreground, #1f1f1f);
      border: 1px solid transparent;
      padding: 6px 12px;
    }
    [role="tab"][aria-selected="true"] {
      border-color: var(--vscode-focusBorder, #005fb8);
      background: var(--vscode-list-activeSelectionBackground, #005fb8);
      color: var(--vscode-list-activeSelectionForeground, #ffffff);
      font-weight: 600;
    }
    .field-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(320px, 1fr));
      gap: 16px;
    }
    .field {
      display: flex;
      flex-direction: column;
      gap: 4px;
      padding: 12px;
      border: 1px solid var(--vscode-panel-border, #cccccc);
      border-radius: 4px;
    }
    .field-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 8px;
    }
    label {
      font-weight: 600;
    }
    .badge {
      font-size: 0.78rem;
      padding: 2px 6px;
      border-radius: 3px;
      border: 1px solid var(--vscode-panel-border, #888888);
    }
    input[type="text"], select {
      font: inherit;
      padding: 6px 8px;
      background: var(--vscode-input-background, #ffffff);
      color: var(--vscode-input-foreground, #1f1f1f);
      border: 1px solid var(--vscode-input-border, #767676);
      border-radius: 2px;
    }
    .checkbox-row {
      display: flex;
      align-items: center;
      gap: 8px;
    }
    .field-desc {
      margin: 4px 0 0;
      font-size: 0.88rem;
      color: var(--vscode-descriptionForeground, #555555);
    }
    table {
      width: 100%;
      border-collapse: collapse;
      margin-bottom: 12px;
    }
    th, td {
      text-align: left;
      padding: 6px 8px;
      border-bottom: 1px solid var(--vscode-panel-border, #cccccc);
    }
    .status-region {
      margin-top: 12px;
      min-height: 1.5em;
      font-weight: 600;
    }
  </style>
</head>
<body>
  <a class="skip-link" href="#main-content">Skip to MSIX properties</a>
  <header>
    <div>
      <h1>MSIX Packaging Properties — ${escapeHtml(projectName)}</h1>
      <p class="subtitle">Project settings save to <code>.msbuildproj</code>; user settings save to <code>.msbuildproj.user</code>.</p>
    </div>
    <div class="actions">
      <button type="button" id="save-button">Save Changes</button>
      <button type="button" class="secondary" data-action="Build">Build MSIX</button>
      <button type="button" class="secondary" data-action="RegisterMsixLayout">Register Layout</button>
      <button type="button" class="secondary" data-action="InstallMsix">Install MSIX</button>
      <button type="button" class="secondary" data-action="UninstallMsix">Uninstall</button>
      <button type="button" class="secondary" data-action="Clean">Clean Layout</button>
    </div>
  </header>

  <nav aria-label="MSIX property categories">
    <div role="tablist" aria-label="MSIX property categories">
      ${allTabsHtml}
    </div>
  </nav>

  <main id="main-content">
    <form id="msix-form" novalidate>
      ${panelsHtml}
      <section role="tabpanel" id="panel-Items" aria-labelledby="tab-Items" tabindex="0" hidden>
        <h2>Project References</h2>
        <table>
          <caption>Referenced projects staged into MsixLayoutDir</caption>
          <thead>
            <tr>
              <th scope="col">Project Path (Include)</th>
              <th scope="col">LayoutDir</th>
              <th scope="col">PublishTarget</th>
              <th scope="col">Action</th>
            </tr>
          </thead>
          <tbody id="refs-body">
            ${refRowsHtml}
          </tbody>
        </table>
        <button type="button" class="secondary" id="add-ref-button">Add Project Reference</button>

        <h2>MSIX Content Items</h2>
        <table>
          <caption>Additional files copied into MsixLayoutDir</caption>
          <thead>
            <tr>
              <th scope="col">Source File (Include)</th>
              <th scope="col">PackagePath</th>
              <th scope="col">Action</th>
            </tr>
          </thead>
          <tbody id="contents-body">
            ${contentRowsHtml}
          </tbody>
        </table>
        <button type="button" class="secondary" id="add-content-button">Add MSIX Content</button>
      </section>
    </form>
    <div id="status-region" class="status-region" role="status" aria-live="polite"></div>
  </main>

  <script nonce="${nonce}">
    (function () {
      const vscode = typeof acquireVsCodeApi === 'function' ? acquireVsCodeApi() : null;
      const tabs = Array.from(document.querySelectorAll('[role="tab"]'));
      const panels = Array.from(document.querySelectorAll('[role="tabpanel"]'));
      const statusRegion = document.getElementById('status-region');

      function activateTab(targetTab) {
        for (const tab of tabs) {
          const isSelected = tab === targetTab;
          tab.setAttribute('aria-selected', String(isSelected));
          tab.tabIndex = isSelected ? 0 : -1;
        }
        for (const panel of panels) {
          panel.hidden = panel.id !== targetTab.getAttribute('aria-controls');
        }
      }

      tabs.forEach((tab, index) => {
        tab.addEventListener('click', () => activateTab(tab));
        tab.addEventListener('keydown', (event) => {
          let nextIndex = -1;
          if (event.key === 'ArrowRight') nextIndex = (index + 1) % tabs.length;
          else if (event.key === 'ArrowLeft') nextIndex = (index - 1 + tabs.length) % tabs.length;
          else if (event.key === 'Home') nextIndex = 0;
          else if (event.key === 'End') nextIndex = tabs.length - 1;
          if (nextIndex >= 0) {
            event.preventDefault();
            tabs[nextIndex].focus();
            activateTab(tabs[nextIndex]);
          }
        });
      });

      function collectPayload() {
        const properties = {};
        document.querySelectorAll('[data-prop-name]').forEach((el) => {
          const name = el.getAttribute('data-prop-name');
          if (!name) return;
          if (el.type === 'checkbox') {
            properties[name] = el.checked ? 'true' : 'false';
          } else {
            properties[name] = el.value;
          }
        });

        const projectReferences = Array.from(document.querySelectorAll('#refs-body tr')).map((row) => ({
          include: row.querySelector('[data-field="include"]')?.value ?? '',
          layoutDir: row.querySelector('[data-field="layoutDir"]')?.value ?? '',
          publishTarget: row.querySelector('[data-field="publishTarget"]')?.value ?? ''
        }));

        const msixContents = Array.from(document.querySelectorAll('#contents-body tr')).map((row) => ({
          include: row.querySelector('[data-field="include"]')?.value ?? '',
          packagePath: row.querySelector('[data-field="packagePath"]')?.value ?? ''
        }));

        return { properties, projectReferences, msixContents };
      }

      document.getElementById('save-button')?.addEventListener('click', () => {
        if (vscode) {
          vscode.postMessage({ type: 'save', payload: collectPayload() });
        }
        if (statusRegion) {
          statusRegion.textContent = 'Saving MSIX packaging settings...';
        }
      });

      document.querySelectorAll('[data-action]').forEach((btn) => {
        btn.addEventListener('click', () => {
          const target = btn.getAttribute('data-action');
          if (vscode && target) {
            vscode.postMessage({ type: 'runTarget', target });
          }
        });
      });

      document.getElementById('add-ref-button')?.addEventListener('click', () => {
        const tbody = document.getElementById('refs-body');
        if (!tbody) return;
        const idx = tbody.querySelectorAll('tr').length;
        const tr = document.createElement('tr');
        tr.innerHTML = '<td><input type="text" aria-label="Project path row ' + (idx + 1) + '" data-field="include" value="" /></td>'
          + '<td><input type="text" aria-label="LayoutDir row ' + (idx + 1) + '" data-field="layoutDir" value="" /></td>'
          + '<td><select aria-label="PublishTarget row ' + (idx + 1) + '" data-field="publishTarget"><option value="">(default)</option><option value="Publish">Publish</option><option value="Build">Build</option><option value="None">None</option></select></td>'
          + '<td><button type="button" class="secondary remove-row">Remove</button></td>';
        tbody.appendChild(tr);
        tr.querySelector('input')?.focus();
      });

      document.getElementById('add-content-button')?.addEventListener('click', () => {
        const tbody = document.getElementById('contents-body');
        if (!tbody) return;
        const idx = tbody.querySelectorAll('tr').length;
        const tr = document.createElement('tr');
        tr.innerHTML = '<td><input type="text" aria-label="Content source row ' + (idx + 1) + '" data-field="include" value="" /></td>'
          + '<td><input type="text" aria-label="PackagePath row ' + (idx + 1) + '" data-field="packagePath" value="" /></td>'
          + '<td><button type="button" class="secondary remove-row">Remove</button></td>';
        tbody.appendChild(tr);
        tr.querySelector('input')?.focus();
      });

      document.addEventListener('click', (event) => {
        const target = event.target;
        if (target && target.classList && target.classList.contains('remove-row')) {
          target.closest('tr')?.remove();
          if (statusRegion) statusRegion.textContent = 'Removed item row.';
        }
      });

      window.addEventListener('message', (event) => {
        if (event.data && event.data.type === 'saved' && statusRegion) {
          statusRegion.textContent = event.data.message || 'Saved MSIX packaging settings.';
        }
      });
    })();
  </script>
</body>
</html>`;
}

function renderPropertyField(prop: MsixPropertyMetadata, currentValue: string | undefined): string {
  const id = `prop-${prop.name}`;
  const descId = `desc-${prop.name}`;
  const badgeText = prop.persistence === 'UserFile' ? 'User file' : 'Project file';
  const effectiveValue = currentValue ?? (prop.defaultValue !== undefined ? String(prop.defaultValue) : '');

  if (prop.type === 'bool') {
    const checked = effectiveValue.toLowerCase() === 'true' ? ' checked' : '';
    return `<div class="field">
            <div class="field-header">
              <div class="checkbox-row">
                <input type="checkbox" id="${escapeAttr(id)}" data-prop-name="${escapeAttr(prop.name)}" aria-describedby="${escapeAttr(descId)}"${checked} />
                <label for="${escapeAttr(id)}">${escapeHtml(prop.displayName)}</label>
              </div>
              <span class="badge">${badgeText}</span>
            </div>
            <p id="${escapeAttr(descId)}" class="field-desc">${escapeHtml(prop.description)}</p>
          </div>`;
  }

  if (prop.type === 'enum' && prop.enumValues) {
    const options = prop.enumValues
      .map((opt) => {
        const selected = opt.name === effectiveValue ? ' selected' : '';
        return `<option value="${escapeAttr(opt.name)}"${selected}>${escapeHtml(opt.displayName)}</option>`;
      })
      .join('');
    return `<div class="field">
            <div class="field-header">
              <label for="${escapeAttr(id)}">${escapeHtml(prop.displayName)}</label>
              <span class="badge">${badgeText}</span>
            </div>
            <select id="${escapeAttr(id)}" data-prop-name="${escapeAttr(prop.name)}" aria-describedby="${escapeAttr(descId)}">${options}</select>
            <p id="${escapeAttr(descId)}" class="field-desc">${escapeHtml(prop.description)}</p>
          </div>`;
  }

  return `<div class="field">
            <div class="field-header">
              <label for="${escapeAttr(id)}">${escapeHtml(prop.displayName)}</label>
              <span class="badge">${badgeText}</span>
            </div>
            <input type="text" id="${escapeAttr(id)}" data-prop-name="${escapeAttr(prop.name)}" value="${escapeAttr(effectiveValue)}" aria-describedby="${escapeAttr(descId)}" />
            <p id="${escapeAttr(descId)}" class="field-desc">${escapeHtml(prop.description)}</p>
          </div>`;
}

function renderProjectRefRow(include: string, layoutDir: string, publishTarget: string, index: number): string {
  const rowNum = index + 1;
  const targets = ['', 'Publish', 'Build', 'None']
    .map((val) => {
      const selected = val === publishTarget ? ' selected' : '';
      return `<option value="${val}"${selected}>${val || '(default)'}</option>`;
    })
    .join('');

  return `<tr>
              <td><input type="text" aria-label="Project path row ${rowNum}" data-field="include" value="${escapeAttr(include)}" /></td>
              <td><input type="text" aria-label="LayoutDir row ${rowNum}" data-field="layoutDir" value="${escapeAttr(layoutDir)}" /></td>
              <td><select aria-label="PublishTarget row ${rowNum}" data-field="publishTarget">${targets}</select></td>
              <td><button type="button" class="secondary remove-row">Remove</button></td>
            </tr>`;
}

function renderMsixContentRow(include: string, packagePath: string, index: number): string {
  const rowNum = index + 1;
  return `<tr>
              <td><input type="text" aria-label="Content source row ${rowNum}" data-field="include" value="${escapeAttr(include)}" /></td>
              <td><input type="text" aria-label="PackagePath row ${rowNum}" data-field="packagePath" value="${escapeAttr(packagePath)}" /></td>
              <td><button type="button" class="secondary remove-row">Remove</button></td>
            </tr>`;
}

function escapeHtml(value: string): string {
  return value
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;');
}

function escapeAttr(value: string): string {
  return escapeHtml(value).replace(/"/g, '&quot;');
}
