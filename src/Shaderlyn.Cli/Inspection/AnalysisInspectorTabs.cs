namespace Shaderlyn.Cli.Inspection;

/// <summary>
/// ビューアーのタブを組み立てる JavaScript。
/// </summary>
internal static partial class AnalysisInspector
{
    /// <summary>タブの定義と初期化。</summary>
    private const string TabsScript = """
        const tabs = [];

        tabs.push({
          label: UI.tabShaderLabTree,
          build: () => treeView([DATA.shaderLab], UI.emptySyntaxTree),
        });

        DATA.programs.forEach((program, index) => {
          tabs.push({
            label: "HLSL " + (index + 1),
            build: () => {
              const box = document.createElement("div");
              box.append(note(fmt(UI.programDeclarationsNote, program.label)));
              box.append(note(UI.macroExpansionNote));
              if (program.hoistedUnits) {
                box.append(note(program.hoistGiveUps
                  ? fmt(UI.hoistedNoteWithGiveUps, program.hoistedUnits, program.hoistGiveUps)
                  : fmt(UI.hoistedNote, program.hoistedUnits)));
              }
              if (program.truncated) {
                box.append(note(UI.truncatedNote));
              }
              box.append(treeView(program.declarations, UI.emptyDeclarations));
              return box;
            },
          });
        });

        // どのシンボルが方法 B (構成ごとの展開) になったか、その原因の #if はどこかを示す。
        // 展開は解析を遅くし、上限に届けば CF0102 になる。書き方で避けられることが多いが、
        // 原因の #if が見えなければ直しようがない。
        tabs.push({
          label: UI.tabSymbols,
          build: () => {
            const box = document.createElement("div");
            box.append(note(UI.symbolsNote));

            DATA.programs.forEach(program => {
              if (!program.symbols) { return; }

              const heading = document.createElement("h3");
              heading.textContent = program.label;
              box.append(heading);

              const rows = [];
              program.symbols.forEach(s => {
                const state = s.label + (s.configurations.length ? " (" + s.configurations.join(" / ") + ")" : "");
                if (!s.reasons.length) {
                  rows.push({ start: 0, length: 0, cells: [s.name, state, "—", ""] });
                  return;
                }
                s.reasons.forEach((r, i) => rows.push({
                  start: r.start,
                  length: r.length,
                  cells: [i === 0 ? s.name : "", i === 0 ? state : "", r.label, r.where],
                }));
              });

              box.append(tableView([UI.colSymbol, UI.colHandling, UI.colDeclineReason, UI.colLocation], rows,
                                   UI.emptySymbols));

              if (program.configurations.length) {
                box.append(note(UI.expandedConfigsPrefix + program.configurations.join(" / ") +
                                UI.expandedConfigsLegend));
              }
            });

            if (DATA.unexploredCombinations.length) {
              const heading = document.createElement("h3");
              heading.textContent = UI.unexploredHeading;
              box.append(heading);
              box.append(tableView([UI.colCombination, UI.colLocation],
                DATA.unexploredCombinations.map(c => ({ start: c.start, length: c.length, cells: [c.label, c.where] })),
                ""));
            }

            return box;
          },
        });

        tabs.push({
          label: "uniform",
          build: () => {
            const rows = [];
            DATA.programs.forEach(program => {
              program.uniforms.forEach(u => rows.push({
                start: u.start,
                length: u.length,
                cells: [u.name, u.type + (u.isArray ? "[]" : ""), u.buffer || "—", program.label],
              }));
            });
            const box = document.createElement("div");
            box.append(note(UI.uniformsNote));
            box.append(tableView([UI.colName, UI.colType, UI.colConstantBuffer, UI.colBlock], rows, UI.emptyUniforms));
            return box;
          },
        });

        tabs.push({
          label: UI.tabExpressionTypes,
          build: () => {
            const box = document.createElement("div");
            box.append(note(UI.expressionsNote));

            const known = DATA.expressions.filter(e => e.type).length;
            box.append(note(fmt(UI.resolvedExpressionsCount, known, DATA.expressions.length)));

            box.append(tableView(
              [UI.colExpression, UI.colType, UI.colSyntax, UI.colLocation],
              DATA.expressions.map(e => ({
                start: e.start,
                length: e.length,
                cells: [
                  { html: "<code>" + esc(e.text) + "</code>" },
                  e.type ? { html: "<b>" + esc(e.type) + "</b>" } : "—",
                  e.kind + (e.expanded ? UI.macroExpandedTag : ""),
                  e.line,
                ],
              })),
              UI.emptyExpressions));

            return box;
          },
        });

        tabs.push({
          label: UI.tabMacros,
          build: () => {
            const box = document.createElement("div");
            box.append(note(UI.macrosNote));
            box.append(tableView(
              [UI.colName, UI.colForm, UI.colBody],
              DATA.macros.map(m => ({
                start: 0,
                length: 0,
                cells: [
                  m.name,
                  m.isFunctionLike ? fmt(UI.macroFunctionLike, m.parameters) : UI.macroObjectLike,
                  { html: "<code>" + esc(m.body.length > 120 ? m.body.slice(0, 120) + "…" : m.body) + "</code>" },
                ],
              })),
              UI.emptyMacros));
            return box;
          },
        });

        tabs.push({
          label: "Properties",
          build: () => tableView(
            [UI.colName, UI.colKind],
            DATA.properties.map(p => ({ start: p.start, length: p.length, cells: [p.name, p.kind] })),
            UI.emptyProperties),
        });

        tabs.push({
          label: UI.tabTokens,
          build: () => {
            const box = document.createElement("div");
            box.append(note(UI.tokensNote));
            box.append(tableView(
              [UI.colTokenKind, UI.colText, UI.colLocation],
              DATA.tokens.map(t => ({
                start: t.start,
                length: t.length,
                cells: [t.kind, { html: "<code>" + esc(t.text) + "</code>" }, t.line],
              })),
              UI.emptyTokens));
            return box;
          },
        });

        tabs.push({
          label: "include",
          build: () => {
            const box = document.createElement("div");
            box.append(note(DATA.hasCompleteDependencies
              ? UI.includesCompleteNote
              : UI.includesIncompleteNote));

            const rows = DATA.resolvedIncludes.map(path => ({
              start: 0,
              length: 0,
              cells: [DATA.unresolvedIncludes.includes(path) ? UI.includeUnresolved : UI.includeResolved, path],
            }));

            box.append(tableView([UI.colStatus, UI.colPath], rows, UI.emptyIncludes));
            return box;
          },
        });

        tabs.push({
          label: fmt(UI.tabDiagnostics, DATA.diagnostics.length),
          build: () => tableView(
            ["ID", UI.colSeverity, UI.colLocation, UI.colMessage],
            DATA.diagnostics.map(d => ({
              start: d.start,
              length: d.length,
              cells: [
                d.id,
                { html: '<span class="sev-' + d.severity + '">' + d.severity + "</span>" },
                d.line,
                d.message,
              ],
            })),
            UI.emptyDiagnostics),
        });

        function showTab(index) {
          const bar = document.getElementById("tabs");
          [...bar.children].forEach((b, i) => b.setAttribute("aria-selected", String(i === index)));
          const panel = document.getElementById("panel");
          panel.replaceChildren(tabs[index].build());
          panel.scrollTop = 0;
        }

        (function init() {
          document.getElementById("title").textContent =
            DATA.shaderName || DATA.filePath.split(/[\/]/).pop();
          document.getElementById("meta").textContent =
            fmt(UI.metaLine, DATA.filePath, DATA.profile, DATA.programs.length);

          const bar = document.getElementById("tabs");
          tabs.forEach((tab, index) => {
            const button = document.createElement("button");
            button.textContent = tab.label;
            button.onclick = () => showTab(index);
            bar.append(button);
          });

          renderSource();

          // ソースをクリックしたら、対応する木のノードを選ぶ。
          // 木からソースへは前から辿れたが、逆が無いと
          // 「この行は木のどこか」を人が目で探すことになる。
          document.getElementById("source").addEventListener("click", selectFromSource);

          showTab(0);
        })();
        """;
}
