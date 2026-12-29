const monacoBase = new URL("/lib/monaco", document.baseURI).href;
const tokenTypes = ["table", "column", "function", "parameter", "keyword", "operator", "string", "number", "comment"];
const services = new Map();
let monacoPromise;
let registered = false;

function loadMonaco() {
    if (monacoPromise)
        return monacoPromise;

    monacoPromise = new Promise((resolve, reject) => {
        window.MonacoEnvironment = { getWorkerUrl: () => `${monacoBase}/vs/base/worker/workerMain.js` };
        const script = document.createElement("script");
        script.src = `${monacoBase}/vs/loader.js`;
        script.onload = () => {
            window.require.config({ paths: { vs: `${monacoBase}/vs` } });
            window.require(["vs/editor/editor.main"], () => resolve(window.monaco), reject);
        };
        script.onerror = reject;
        document.head.appendChild(script);
    });
    return monacoPromise;
}

function serviceFor(model) {
    return services.get(model.uri.toString());
}

function toRange(monaco, model, start, length) {
    const from = model.getPositionAt(start);
    const to = model.getPositionAt(start + length);
    return new monaco.Range(from.lineNumber, from.column, to.lineNumber, to.column);
}

function completionKind(monaco, kind) {
    const kinds = monaco.languages.CompletionItemKind;
    return [kinds.Struct, kinds.Field, kinds.Function, kinds.Variable, kinds.Keyword, kinds.Operator][kind] ?? kinds.Text;
}

function register(monaco) {
    if (registered)
        return;
    registered = true;

    monaco.languages.register({ id: "nyraql" });
    monaco.languages.setLanguageConfiguration("nyraql", {
        comments: { lineComment: "//" },
        brackets: [["(", ")"]],
        autoClosingPairs: [{ open: "(", close: ")" }, { open: "\"", close: "\"" }, { open: "'", close: "'" }],
    });
    monaco.languages.setMonarchTokensProvider("nyraql", {
        keywords: ["let", "where", "project", "extend", "summarize", "sort", "by", "asc", "desc", "take", "top", "distinct", "count", "join", "union", "on", "inner", "left", "datetime", "and", "or", "not", "in", "contains", "startswith", "endswith", "true", "false", "null"],
        tokenizer: {
            root: [
                [/\/\/.*$/, "comment"],
                [/"([^"\\]|\\.)*("|$)/, "string"],
                [/'([^'\\]|\\.)*('|$)/, "string"],
                [/\d+(\.\d+)?(ms|d|h|m|s)\b/, "number"],
                [/\d+(\.\d+)?/, "number"],
                [/project-(away|rename)\b/, "keyword"],
                [/!(in|contains|startswith|endswith)\b/, "keyword"],
                [/[A-Za-z_]\w*/, { cases: { "@keywords": "keyword", "@default": "identifier" } }],
                [/[|=<>!~+\-*\/%]+/, "operator"],
            ],
        },
    });
    monaco.editor.defineTheme("nyraql", {
        base: "vs",
        inherit: true,
        rules: [
            { token: "table", foreground: "8250df", fontStyle: "bold" },
            { token: "column", foreground: "0550ae" },
            { token: "function", foreground: "953800" },
            { token: "parameter", foreground: "6e7781", fontStyle: "italic" },
            { token: "keyword", foreground: "cf222e" },
            { token: "operator", foreground: "6e7781" },
            { token: "string", foreground: "0a3069" },
            { token: "number", foreground: "116329" },
            { token: "comment", foreground: "8c959f", fontStyle: "italic" },
        ],
        colors: {},
    });

    monaco.languages.registerCompletionItemProvider("nyraql", {
        triggerCharacters: ["|", "(", ",", " ", "@"],
        async provideCompletionItems(model, position) {
            const service = serviceFor(model);
            if (!service)
                return { suggestions: [] };

            const items = await service.invokeMethodAsync("GetCompletions", model.getValue(), model.getOffsetAt(position));
            return {
                suggestions: items.map((item, i) => ({
                    label: item.label,
                    kind: completionKind(monaco, item.kind),
                    detail: item.detail ?? undefined,
                    documentation: item.documentation ? { value: item.documentation } : undefined,
                    insertText: item.insertText,
                    insertTextRules: item.isSnippet ? monaco.languages.CompletionItemInsertTextRule.InsertAsSnippet : undefined,
                    range: toRange(monaco, model, item.start, item.length),
                    sortText: String(i).padStart(4, "0"),
                })),
            };
        },
    });

    monaco.languages.registerSignatureHelpProvider("nyraql", {
        signatureHelpTriggerCharacters: ["(", ","],
        signatureHelpRetriggerCharacters: [":"],
        async provideSignatureHelp(model, position) {
            const service = serviceFor(model);
            if (!service)
                return null;

            const help = await service.invokeMethodAsync("GetSignatureHelp", model.getValue(), model.getOffsetAt(position));
            if (!help)
                return null;
            return {
                value: {
                    signatures: [{
                        label: help.label,
                        documentation: help.documentation ? { value: help.documentation } : undefined,
                        parameters: help.parameters.map(p => ({ label: p.label, documentation: p.documentation ? { value: p.documentation } : undefined })),
                    }],
                    activeSignature: 0,
                    activeParameter: Math.max(0, help.activeParameter),
                },
                dispose() {
                },
            };
        },
    });

    monaco.languages.registerDocumentFormattingEditProvider("nyraql", {
        async provideDocumentFormattingEdits(model) {
            const service = serviceFor(model);
            if (!service)
                return [];

            const formatted = await service.invokeMethodAsync("Format", model.getValue());
            return formatted == null || formatted === model.getValue()
                ? []
                : [{ range: model.getFullModelRange(), text: formatted }];
        },
    });

    monaco.languages.registerHoverProvider("nyraql", {
        async provideHover(model, position) {
            const service = serviceFor(model);
            if (!service)
                return null;

            const hover = await service.invokeMethodAsync("GetHover", model.getValue(), model.getOffsetAt(position));
            return hover ? { range: toRange(monaco, model, hover.start, hover.length), contents: [{ value: hover.markdown }] } : null;
        },
    });

    monaco.languages.registerDocumentSemanticTokensProvider("nyraql", {
        getLegend: () => ({ tokenTypes, tokenModifiers: [] }),
        async provideDocumentSemanticTokens(model) {
            const service = serviceFor(model);
            if (!service)
                return { data: new Uint32Array() };

            const tokens = await service.invokeMethodAsync("GetSemanticTokens", model.getValue());
            const data = [];
            let previousLine = 0;
            let previousCharacter = 0;
            for (const token of tokens) {
                const position = model.getPositionAt(token.start);
                const line = position.lineNumber - 1;
                const character = position.column - 1;
                data.push(line - previousLine, line === previousLine ? character - previousCharacter : character, token.length, token.kind, 0);
                previousLine = line;
                previousCharacter = character;
            }
            return { data: new Uint32Array(data) };
        },
        releaseDocumentSemanticTokens() {
        },
    });
}

export async function create(element, service, code) {
    const monaco = await loadMonaco();
    register(monaco);

    const model = monaco.editor.createModel(code, "nyraql");
    services.set(model.uri.toString(), service);
    const editor = monaco.editor.create(element, {
        model,
        theme: "nyraql",
        automaticLayout: true,
        minimap: { enabled: false },
        fontSize: 14,
        fontFamily: "Consolas, 'Cascadia Code', monospace",
        scrollBeyondLastLine: false,
        renderLineHighlight: "none",
        "semanticHighlighting.enabled": true,
        quickSuggestions: { other: true, comments: false, strings: false },
    });

    const update = async () => {
        const version = model.getVersionId();
        const diagnostics = await service.invokeMethodAsync("OnCodeChanged", model.getValue());
        if (model.isDisposed() || model.getVersionId() !== version)
            return;
        monaco.editor.setModelMarkers(model, "nyraql", diagnostics.map(d => {
            const range = toRange(monaco, model, d.start, d.length);
            return {
                severity: d.isWarning ? monaco.MarkerSeverity.Warning : monaco.MarkerSeverity.Error,
                message: d.message,
                startLineNumber: range.startLineNumber,
                startColumn: range.startColumn,
                endLineNumber: range.endLineNumber,
                endColumn: range.endColumn,
            };
        }));
    };
    model.onDidChangeContent(update);
    await update();

    return {
        setValue(value) {
            model.setValue(value);
        },
        dispose() {
            services.delete(model.uri.toString());
            editor.dispose();
            model.dispose();
        },
    };
}
