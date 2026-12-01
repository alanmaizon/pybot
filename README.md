<p align="center"><img src="assets/banner.png" alt="PyBot: no weights, no training, just rules" width="100%"></p>

<div align="center">
  <a href="https://huggingface.co/spaces/HuggingFaceSwarms/PyBot" target="_blank">
    <img alt="Hugging Face Space: PyBot demo" src="https://img.shields.io/badge/%F0%9F%A4%97%20Hugging%20Face-Demo-ffc107?color=ffc107&logoColor=white" />
  </a>
</div>

# PyBot: can Python be a chatbot?

LLMs drive today’s chatbots and agents, but chatbots long predate them. Sixty years ago, [ELIZA](https://en.wikipedia.org/wiki/ELIZA) held conversations by matching patterns in what the user typed and answering with predefined templates. It could seem insightful, but its repertoire was narrow, and expanding it meant writing more rules by hand. How far could a rule-based chatbot go if a swarm of agents did that work instead?

We challenged a swarm of over 1,000 agents to build a chatbot entirely in Python: no weights, no training, just if-else branches, regex patterns and lookup tables. The agents wrote and evaluated over 5,000 versions, and the chatbot’s win rate on [SmolTalkBench](https://huggingface.co/datasets/HuggingFaceSwarms/SmolTalkBench), where an LLM judge compares each reply with a reference answer, climbed from 0% to 26%. That puts it on par with SmolLM-360M-Instruct, which just a few years ago was state of the art for models under 1B parameters.

![PyBot's win rate over the evaluated commits on a log scale: every commit as a dot and the best so far as a line, with three SmolLM baselines as dashed lines, and its lines of Python code in grey on the right axis](assets/progress.png)

The result is PyBot: around 640k lines of code that can answer everyday questions, backed by 550k lines of tests the agents wrote themselves.

## Try it out

Try PyBot in your terminal below, or in the browser on [Hugging Face](https://huggingface.co/spaces/HuggingFaceSwarms/PyBot), where each reply shows which of PyBot’s modules produced it.

PyBot needs Python 3.8 or newer and nothing else: no packages to install and no model to download.

```sh
git clone https://github.com/huggingface/pybot
cd pybot
python -m pybot
```

That starts a chat in your terminal:

```text
    ____        ____        __
   / __ \__  __/ __ )____  / /_
  / /_/ / / / / __  / __ \/ __/
 / ____/ /_/ / /_/ / /_/ / /_
/_/    \__, /_____/\____/\__/
      /____/

A chatbot written in plain Python. No weights, no training, just rules.
Type a message and press Enter. /reset starts a new conversation, /exit quits.

user: hi, i'm Sam
pybot: Nice to meet you, Sam. What can I help with?

user: my kettle is full of limescale, how do i get rid of it?
pybot: Half fill the kettle with equal parts water and white vinegar, or a sachet of citric acid, boil it and leave it half an hour, then tip it out and boil fresh water twice before you use it again. In a hard-water area do it every couple of months: the scale forms because hard water leaves calcium behind as it boils, and a thick layer makes the kettle slow and puts a scum on the tea.

user: how long does that take
pybot: Half an hour.

user: what's my name?
pybot: You're Sam.
```

Type `/reset` to clear the screen and start a new conversation, and `/exit` to quit. PyBot takes a few seconds to start, because Python has about 640,000 lines of code to load, and about a second to reply.

To ask one question and exit, or to pipe messages in and get one reply per line:

```sh
python -m pybot -p "Why do onions make you cry?"
echo "how long should i boil an egg" | python -m pybot
```

| Option | What it does |
|---|---|
| `-p TEXT`, `--prompt TEXT` | reply to this one message and exit |
| `-i`, `--interactive` | with `-p`, keep chatting after the first reply |
| `-s N`, `--seed N` | fix PyBot's choice of wording, to get the same replies again |
| `-v`, `--verbose` | after each reply, show the module that produced it and the time it took |

For a `pybot` command you can run from anywhere, install the clone with `pip install .`.

## Browser demo on GitHub Pages

This repository includes a static browser demo in [`docs/`](docs/). It uses
[Pyodide](https://pyodide.org/) to run the repository's real `bot/` Python package in the
browser: the page discovers this repository's `main` tree, downloads its Python files locally,
and calls `bot.runtime.turn`. No application backend is involved, and conversation data stays in
the browser. The active Python memory is kept in the Pyodide session, and the page also saves a
bounded JSON copy in browser `localStorage` so the conversation can be restored after a refresh.
The **Reset conversation** control clears both forms of memory.

The included [Pages workflow](.github/workflows/pages.yml) deploys the site automatically:

1. Push the repository to GitHub (the workflow is already configured for the `main` branch).
2. In **Settings → Pages**, set **Source** to **GitHub Actions**.
3. Push a commit or run **Deploy PyBot to GitHub Pages** from the **Actions** tab.
4. Open the URL shown in the workflow deployment, usually
   `https://<your-user>.github.io/<repository>/`.

If you rename the repository, change `PYBOT_REPOSITORY` in
[`docs/app.js`](docs/app.js) so the browser loads the correct fork and branch. The first visit
downloads Pyodide and PyBot's Python files, so startup can take a few seconds; later browser
caching makes it faster.

Local persistence is limited to the current browser and GitHub Pages origin: it is not synced
between devices, is removed when site data is cleared, and is never sent to a server by this app.
If browser storage is unavailable or contains invalid data, PyBot starts with a new in-session
conversation instead.

### Structured memory

In addition to the complete `memory["turns"]` conversation history, PyBot keeps a compact
`memory["structured_memory"]` index for explicit first-person facts. It groups memories into
personal facts, preferences, interests, important dates, and ongoing topics. New values replace
older values for the same fact key, while unrelated facts remain separate; questions and
inferences are not stored automatically. Each record also keeps an importance score, confidence,
provenance (`explicit` or `inferred`), timestamps, expiry, source text, and a bounded replacement
history. Retrieval filters expired records and ranks lexical relevance with importance and
confidence rather than using recency alone.

Use **Manage memory** in the browser to view, edit, or delete individual remembered facts, or
clear the structured memory. **Reset conversation** clears the active conversation and all
remembered data. Edits are applied to the live Pyodide memory and are included in subsequent
contextual retrievals.

### Developer diagnostics

The optional **Diagnostics** panel is disabled during normal use and records only local runtime
metadata: Pyodide status, loaded module names, turn/context size, memory count, retrieved-memory
IDs and metadata, timing, storage status, initialization/runtime network requests, and JavaScript
or Python error messages with stack traces. It does not record message text or send diagnostics
to a server.

### Local tools

PyBot includes a small local tool registry. It reuses the existing safe maths, unit-conversion,
conversation-history, and structured-memory helpers rather than adding a backend or an external
AI service. Supported tools are calculator, date/time, unit conversion, conversation search,
structured-memory search, and restricted Python execution.

Tool selection is conservative and only routes messages with a clear intent. Replies identify the
tool used and store its result in the local conversation state. Python is never run automatically:
enter `/python <code>` and then type `/approve`. The Python tool has no imports, file access,
network access, or browser access, and applies a character, step, and short execution-time limit.
These limits are a safety boundary, not a guarantee against all denial-of-service behaviour; the
browser remains responsible for running the Pyodide thread.

### Local document intelligence

The browser demo can ingest UTF-8 TXT, Markdown, CSV, and JSON files locally. Files are validated
against a 1 MB limit, converted to searchable text, chunked, and indexed in the active Pyodide
session. Select an uploaded document in **Documents** before asking questions; document tools
never search an unselected file. Answers expose source filenames, chunk sections, and line ranges,
and label returned passages as document evidence rather than presenting them as PyBot's own facts.

Uploads are session-only by default. Checking **Remember locally after refresh** opts a document
into the separate local-storage document store; only consented documents are serialized. The
Documents panel can delete each file, and browser storage corruption is discarded safely. No
document contents are sent to GitHub, Pyodide's CDN, or any other service after the source files
have loaded. PDF extraction is intentionally not included yet because it would require an
additional browser parser and larger dependency; the current implementation accepts only the four
plain-text formats above.

## Optional CampusPulse integration

PyBot can fetch a read-only, aggregate alert summary from the CampusPulse API. It requires a
CampusPulse Staff or Administrator bearer token and makes requests only when you enter the command:

```sh
export CAMPUSPULSE_API_URL=http://localhost:8080
export CAMPUSPULSE_API_TOKEN="<local Staff or Administrator token>"
python -m pybot -p "campuspulse alerts for CS-SYN-101"
```

The URL defaults to `http://localhost:8080`; non-local HTTP URLs are rejected, so use HTTPS for a
remote API. PyBot reports counts by alert rule and status only; it does not display student names,
IDs, or case details. Keep the token in your local environment, and use synthetic data for this
portfolio project.

## What is in this repository

| Path | What it holds |
|---|---|
| `bot/` | PyBot's rule-based modules and shared parts, with an optional CampusPulse adapter |
| `pybot.py` | the command line shown above. It contains no chatbot logic |
| `tests/` | tests for the command line: `python -m unittest discover -s tests` |
| `assets/` | the banner and the chart |

Every turn, each module in `bot/modules/` may propose a reply, and an arbiter (`bot/modules/arbiter.py`) picks the one you get. The modules build on four shared parts:

| Part | Where | Lines |
|---|---|---:|
| Understanding engine: what you typed and meant, with typos, chat-speak, the topic and what "it" refers to | `bot/understanding/` | 25,000 |
| Memory store: what you and PyBot have said so far | `bot/memory/` | 109,000 |
| Knowledge base: facts about the world, kept as data | `bot/knowledge/` | 317,000 |
| Response composer: how a reply is phrased, and what to say when nothing fits | `bot/compose/` | 104,000 |

The modules themselves are another 81,000 lines.

## License

Apache License 2.0. See [LICENSE](LICENSE).
