# envdiff

Compare two dotenv files and fail the build when they drift apart.

`.env.example` goes stale the moment someone adds a key and forgets to document
it, and you find out in production. `envdiff` is a single binary that compares
two env files, exits non-zero when they disagree, and — because CI logs are
rarely private — fingerprints values instead of printing them.

```
$ envdiff .env.example .env
missing in .env (2):
  - STRIPE_WEBHOOK_SECRET
  - SENTRY_DSN

different values (1):
  ~ DATABASE_URL
      .env.example: 3f2a91c7/38
      .env: c81d0be4/52

3 difference(s).
Values shown as sha256/length. Pass --show-values to print them.
```

## Install

```sh
git clone https://github.com/rikusato0/envdiff
cd envdiff
dotnet publish src/EnvDiff -c Release -r win-x64   # or linux-x64, osx-arm64
```

The published binary is self-contained and trimmed — no .NET runtime needed on
the target machine.

## Usage

```
usage: envdiff [options] <left.env> <right.env>

options:
  -k, --keys-only          compare which keys exist, ignore values
      --ignore KEY         exclude a key (repeatable)
      --ignore-pattern RE  exclude keys matching a regex
      --show-values        print values instead of sha256 fingerprints
      --json               emit JSON
  -q, --quiet              no output, exit code only
      --version            print version and exit
  -h, --help               show this help
```

### In CI

The common check — every key in the template exists in the real file, values
irrelevant:

```yaml
- name: env template is current
  run: envdiff .env.example .env --keys-only
```

Ignore the keys your CI injects itself:

```sh
envdiff .env.production .env.staging --ignore-pattern '^(CI_|BUILD_)'
```

## Why values are fingerprinted

An env file is mostly secrets, and a CI log is mostly public. Printing a
mismatched `DATABASE_URL` to diagnose a config drift is how credentials end up
in a build artifact that outlives the incident.

So by default `envdiff` prints `sha256/length` — the first 8 hex characters of
the value's SHA-256 plus its length. That is enough to answer the question you
actually have (*is the API key the same in both environments?*) without putting
the key on screen. Pass `--show-values` when you are on your own machine and
want to see them.

## Parsing

Strict on purpose: a line that is neither blank, a comment, nor an assignment is
an error with a file and line number, not something quietly skipped. A config
diff that silently ignores half its input is worse than no diff at all.

| Input | Result |
|---|---|
| `A=1` | `A` → `1` |
| `export A=1` | `A` → `1` |
| `A="hello world"` | `A` → `hello world` |
| `A="line\nbreak"` | `A` → `line`, newline, `break` |
| `A='no \n escape'` | `A` → `no \n escape` (single quotes are literal) |
| `A=value  # note` | `A` → `value` |
| `A=#ff0000` | `A` → `#ff0000` (a `#` mid-value is not a comment) |
| `A=` | `A` → empty string |
| `A=1` twice | last wins, with a warning on stderr |
| `JUST_A_KEY` | error: `file:12: expected KEY=VALUE` |

Keys are compared case-sensitively: `PATH` and `Path` are different variables.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | The two files agree |
| 1 | They differ |
| 2 | Bad arguments, missing file, or a parse error |

## License

MIT — see [LICENSE](LICENSE).
