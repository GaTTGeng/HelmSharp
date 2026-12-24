# Template-function compatibility matrix

This is the maintained inventory for HelmSharp's managed renderer. It is an implementation-status document, not a blanket assertion that arbitrary charts render identically. The golden suite remains chart-scoped regression evidence.

## Baseline and method

This audit counts distinct, case-sensitive function names in a stock **Helm v4.2.2** render. The Linux CLI used for the audit reports Go 1.26.4 in `helm version`. The `go 1.26.0` directive in [Helm's module file](https://github.com/helm/helm/blob/v4.2.2/go.mod) is a minimum, not the binary's build version.

1. [Sprig v3.3.0](https://github.com/Masterminds/sprig/blob/v3.3.0/functions.go) supplies 209 names. [Helm's function map](https://github.com/helm/helm/blob/v4.2.2/pkg/engine/funcs.go) removes `env` and `expandenv`, leaving 207. Of the 16 entries Helm adds, three replace Sprig implementations: `fromJson`, `toJson` and `mustToJson`. This gives **220** distinct map keys (207 + 13).
2. [Go 1.26.4 `text/template`](https://github.com/golang/go/blob/go1.26.4/src/text/template/funcs.go) supplies 19 built-ins. Sprig's `slice` takes precedence, so only 18 are additional. This gives **238 callable names**. All 238 parsed in a skipped branch of a client-only `helm template` chart; separate references to `env`, `expandenv` and `mustSortAlpha` failed at parse time. This checks registration, not behavior.
3. Including the two excluded Sprig names gives **240 upstream entries**. Adding the renderer-only `mustSortAlpha` gives **241 entries** below. Supported names were checked against `EvaluateExpression` and `ApplySimpleFunction` in `HelmTemplateRenderer`.

Names shared with Sprig are listed under Sprig even when Helm replaces the implementation. [Helm's engine](https://github.com/helm/helm/blob/v4.2.2/pkg/engine/engine.go) binds `include`, `tpl` and `required` at render time, overrides `fail`, supplies a cluster-backed `lookup` only with a client outside lint mode and replaces `getHostByName` with an empty-string result when DNS is disabled. Functions supplied by SDK callers are outside this inventory.

| Status | Count | Meaning |
| --- | ---: | --- |
| Supported | 218 | The managed renderer dispatches the function. Focused and golden tests protect the current surface; direct per-function Helm CLI coverage is tracked by #214. |
| Unsupported | 21 | The renderer produces `Helm template function '<name>' is not supported by the managed renderer.`; `Render()` adds the template path. |
| Intentionally excluded | 2 | Helm removes this Sprig helper from its function map. HelmSharp rejects it with the same path-aware diagnostic. |

### Changes from Helm v3.21.3

[Helm v3.21.3](https://github.com/helm/helm/blob/v3.21.3/pkg/engine/funcs.go) [pinned the same Sprig version](https://github.com/helm/helm/blob/v3.21.3/go.mod) and removed the same two names. The 18 additional Go built-ins match the previous inventory. No default function was removed or renamed.

- **Two new names:** `mustToToml` and `mustToYaml` fail rendering on encoding errors. The non-`must` versions return error text and an empty string, respectively. Neither new name is supported here.
- **One changed implementation:** v3 used [Sprig's `mustToJson`](https://github.com/Masterminds/sprig/blob/v3.3.0/defaults.go), which returns an error alongside the string. Helm v4 panics on a marshal error; Go's template engine catches it. Both fail rendering. We count this supported name once; JSON escaping can still differ between renderers. Unlike the [v3 engine](https://github.com/helm/helm/blob/v3.21.3/pkg/engine/engine.go), v4 can show nested execution errors as a multiline trace, so exact diagnostics can differ.
- **One inventory correction:** Sprig already registered the deprecated `trimall` alias in both versions. It was missing from the old count of 217 map keys (actually 218). The managed renderer supports `trimAll`, not `trimall`. Use `trimAll` in portable charts.

## Named CLI checks

The Supported lists in this v4 matrix are the source for the [#357 ownership checks](https://github.com/GaTTGeng/HelmSharp/issues/357) and [#363 coverage reconciliation](https://github.com/GaTTGeng/HelmSharp/issues/363). `tests/HelmSharp.Tests/TemplateFunctionParity/FunctionParityManifest.cs` assigns the 217 supported upstream names to #358–#362. `mustSortAlpha` is a renderer-only extension. A pending assignment is **not** a passing test. Unsupported and intentionally excluded names do not enter the parity count.

Run `dotnet test tests/HelmSharp.Tests --filter FullyQualifiedName~TemplateFunctionParity`. The ownership checks read both matrices even without Helm. With Helm available, the initial cases compare direct, pipeline and invalid-range calls to `substr` and check the version and variant of `uuidv4` independently in each renderer. Case output records the actual CLI version alongside the CI pin. These probes do not establish full parity for either family.

### Text, regular expressions, paths, URLs, JSON, encodings and digests

`TextFunctionCases` checks all 76 names in this group against Helm CLI v4.2.2. Each has a direct and a pipeline call with the same operands. With 228 boundary cases, this gives 380 probes. Of these, 346 match on the observed value or failure, including 71 shared errors for invalid arguments, ranges, counts, patterns, URL and JSON inputs. The probes compare the basename and rootedness of `clean` results separately, never the machine's working directory. They normalize CRLF to LF for wrapped lines and pretty JSON.

The other 34 probes **record differences, not parity**:

- 32 return different values. Examples include piped `cat` and regex argument order, count limits in `regexFindAll` and `regexSplit`, Unicode truncation, JSON escaping and Base32 padding. For `adler32sum "chart"`, Helm returns the decimal string `101646867`; the managed renderer returns `060f0213` in hexadecimal.
- Two return a value in Helm but throw here. With an unclosed character class, `regexMatch` returns false in Helm and raises `RegexParseException` here. For invalid Base64, `b64dec` returns diagnostic text in Helm and raises `FormatException` here.

The 80 probes for `regexQuoteMeta` and the five strict regex functions below cover direct and pipeline calls, capture expansion, counts and invalid arguments. The pipeline supplies the **last** argument: the input to `mustRegexFind` or `mustRegexMatch`, the limit for `mustRegexFindAll` or `mustRegexSplit`, and the replacement for `mustRegexReplaceAll`.

- `regexQuoteMeta` escapes [Go regexp](https://github.com/golang/go/blob/go1.26.4/src/regexp/regexp.go) metacharacters, not spaces or `#`. In a replacement, `$1x` names one capture; `${1}x` appends `x` to capture 1. Use `$$` for a dollar sign. The existing `mustRegexReplaceAllLiteral` still inserts replacement text verbatim.
- A positive limit bounds matches or fields; the last split field retains the remainder. Negative means unlimited. Zero, or a find-all with no match, yields a nil slice (length zero, JSON `null`).
- An invalid pattern fails the strict call, including `mustRegexMatch`, rather than returning false. [Sprig's strict helpers](https://github.com/Masterminds/sprig/blob/v3.3.0/regex.go) return errors instead of panicking. The managed renderer reports an `InvalidOperationException` naming the helper. Matching uses .NET's culture-invariant, non-backtracking engine with a two-second match timeout. This is not a full Go regexp implementation; character classes, Unicode rules, flags and supported pattern syntax can differ.

`osBase`, `osClean`, `osDir`, `osExt` and `osIsAbs` use the renderer host’s [Go-style filepath rules](https://github.com/golang/go/blob/go1.26.4/src/internal/filepathlite/path.go), not the target cluster’s OS. They operate on strings without reading files or resolving a working directory. `osClean` keeps relative paths relative, `osBase` drops trailing separators, `osDir` returns `.` for a plain filename and `osExt` keeps the last dot, including in `.values`. The unprefixed helpers are unchanged.

- On Unix only `/` separates components. `osBase` of `charts\blue` returns `charts\blue` and `/charts` is absolute.
- On [Windows](https://github.com/golang/go/blob/go1.26.4/src/internal/filepathlite/path_windows.go) both separators work; cleaned paths use `\`. The same basename is `blue`. `C:\charts` and `\\demo\charts` are absolute; `C:charts` and `/charts` are not.
- The 60 new CLI comparisons ran on Linux with Helm v4.2.2. Unit tests exercise both sets of lexical rules; they do not replace a native Windows Helm run.

### Numeric helpers, semantic versions and Go built-ins

`NumericFunctionCases` checks 45 supported names against Helm CLI v4.2.2. Of 232 cases, 206 match on the observed value or failure, including numeric conversions, direct and piped calls, and `max` without arguments. The remaining 26 **record differences, not parity**:

- 15 calls return different values. For example, `add 9007199254740992 1` loses the increment here, `div 5 2` returns 2.5 instead of 2, and `len "雪"` returns 1 instead of 3 UTF-8 bytes. The probes also cover rounding, pipeline order, `and` with strings, and `printf` precision, mixed verbs and diagnostic text.
- 11 calls fail in Helm but return a value here. These include wrong argument counts, division or remainder by zero, invalid versions and constraints, comparison and indexing errors, and a missing `printf` format. A missing operand for an existing format is different: Helm returns text such as `%!d(MISSING)`.

`int`, `int64` and `add1` read strings as signed 64-bit integers. A leading zero or `0o` selects octal, `0x` hexadecimal and `0b` binary. Use `"10"` for decimal ten, not `"010"`. As in Helm CLI v4.2.2, `add1 "010"` returns 9 and `"0xff" | add1` returns 256. A zero fractional suffix such as `.00` is stripped before parsing. Surrounding whitespace, nonzero fractions and out-of-range strings convert to zero: `add1 "2.8"` returns 1, while `add1 2.8` returns 3. Incrementing the maximum signed integer wraps to the minimum.

`add`, `sub`, `mul`, `div`, `mod`, `max` and `min` apply the same conversion to string operands before their existing floating-point calculations. The precision, division and pipeline-order differences above still apply. `atoi` remains decimal and `toDecimal` remains octal.

Sprig registers `biggest` as an alias for its integer `max`. It needs at least one operand, supplied directly or through a pipeline. A missing key piped to `biggest` counts as zero; calling `biggest` without an operand fails. It compares signed 64-bit integers, preserving values above 2⁵³. Numeric fractions truncate toward zero. Invalid or out-of-range integer strings count as zero, whereas an oversized bare decimal integer literal fails.

The managed `max` retains its existing floating-point behavior. For example, `biggest 2.9 1` gives 2 as in Helm CLI v4.2.2, while `max 2.9 1` here gives 2.9.

`seq END` starts at 1. `seq START END` chooses the direction; `seq START STEP END` uses the given step. The result is a space-separated string, including the endpoint if reached. For example, `1 | seq 6 -2` gives `6 4 2`. The result is empty for zero or more than three arguments, a zero step, or a step in the wrong direction. Arguments must fit Go's `int` parameter. Use `int` to convert a string or another numeric type first.

`toStrings` wraps a scalar or map in a one-element string list. For a collection it preserves order and skips top-level nils, formatting each nested list or map as one string. Nil alone gives an empty list. The managed renderer limits `seq` to 100,000 output items and `toStrings` to 100,000 visited values and a nesting depth of 64. Exceeding a limit fails rendering rather than truncating the result.

`add1f` takes one operand; `addf` accepts any number and returns zero with none. `subf`, `mulf`, `divf`, `maxf` and `minf` require at least one. The pipeline supplies the **last** operand: `1.5 | divf 36 2` gives 12. The result is a `float64`. Numeric strings can include fractions or exponents; invalid strings and missing keys count as zero. A zero divisor stops rendering.

Arithmetic uses decimal steps after conversion to `float64`, so `addf 0.1 0.2` gives 0.3. Each division rounds to 16 fractional places, with ties away from zero: `divf 1 3 2` gives 0.1666666666666667. `maxf` and `minf` compare the floating-point values directly. These helpers use Go’s default number spelling for display, such as `1e+06` for one million. The existing `printf` limitations above still apply.

The `semver` and `semverCompare` cases cover normalization, compound constraints and prereleases in templates. They do not exercise the chart's `kubeVersion` validator.

### Collections, defaults, reflection and merge

`CollectionFunctionCases` exercises 60 supported names against Helm CLI v4.2.2. Of 214 probes, 203 match on the observed value or failure, including nil and empty inputs, nested writes after copying, in-place `set`/`unset`, and list type and bounds errors. The chart sorts `keys` and `values` before comparison because map order is unspecified.

With no arguments, `all` is true and `any` is false. Both evaluate every argument before testing it, so `any true (fail "stop")` still fails. A missing key piped to `all` counts as one empty operand. The other empty values are nil, false, numeric zero and zero-length strings, lists and maps. Only length matters for the latter three: `all "false" " " (list false)` is true. This does not change the existing `empty` helper.

`list 1 2 3 | chunk 2` gives `[[1 2] [3]]`. `mustChunk` groups the same way. Use a positive integer size: zero fails, while negative sizes follow Sprig v3.3.0 and can fail, yield no groups or keep a singleton. For a scalar instead of a list, Sprig's `chunk` panics and `mustChunk` returns an error. Both stop rendering.

For an empty list, `mustFirst` and `mustLast` return nil; `mustRest` and `mustInitial` return a nil slice (JSON `null`). Removing the only element yields an empty list (JSON `[]`). `mustSlice LIST [START [END]]` excludes the end index. The pipeline supplies the last argument, so `2 | mustSlice (list 1 2 3) 1` gives `[2]`. An empty input returns nil; invalid bounds on a nonempty list fail. The managed renderer copies at most 100,000 elements per call. Displaying a group or slice visits at most 100,000 values with a nesting limit of 64. Exceeding a limit fails rendering. Existing helpers such as `slice` are unchanged.

The other 11 probes **record differences, not parity**. They assert each renderer's result separately and fail if the difference changes or disappears:

- `empty "false"` is false in Helm but true here. A missing `get` returns an empty string in Helm and null here. For a string, `typeOf` reports `string` versus `System.String`.
- `prepend` and `mustPrepend` interpret list and item positions differently. A list piped to `concat` goes last in Helm but first here.
- `merge`, `mustMerge`, `mergeOverwrite` and `mustMergeOverwrite` add a new top-level key to the destination in Helm. Here only the returned map receives that key, while a shared nested map can still change. For conflicting nonempty leaves, Helm's non-overwrite pair keeps the destination value; the renderer takes the source value.
- Helm can use spare capacity to extend a slice: `mustSlice (mustSlice (list 1 2 3) 0 1) 0 3` gives `[1 2 3]`. The managed renderer rejects this call because it bounds a new slice to the items visible in the current one.

### Time and generated values

Of the 25 names assigned to #362, 23 have named checks against Helm CLI v4.2.2. Of 116 probes, 90 agree on the observed value, failure or shape. The remaining 26 **record differences, not parity**. Checks for `bcrypt` and `genPrivateKey` are still pending.

- Fixed dates cover offsets, pre-epoch instants and the zone argument at the end of a pipeline. Each renderer’s `now` must be a timestamp with an explicit offset or `Z`, within two minutes of the test clock.
- The random-string probes check length and character class, not the distribution of characters. `randAscii` need only produce printable ASCII in this check. The `randInt` checks use a lower-inclusive, upper-exclusive interval. For `shuffle`, the probes compare character counts and allow the original order. The UUID check verifies version and variant.
- In 13 probes both renderers succeed but differ. For example, `duration "3661"` gives `1h1m1s` in Helm and `0d 1h 1m 1s` here. The managed renderer reads `durationRound` inputs as seconds rather than parsing Go duration strings. The probes also record how `date` handles Unix seconds, whether `now | unixEpoch` returns digits, and the ignored piped length in calls such as `4 | randAlpha` (4 characters in Helm, 10 here).
- Helm rejects the other 13 calls, while the managed renderer returns a value. These include quoted length arguments, an empty interval supplied by pipeline to `randInt`, and extra arguments to `now` and `uuidv4`.

## Sprig v3.3.0

### Supported (192)

`abbrev`, `abbrevboth`, `add`, `addf`, `add1`, `add1f`, `adler32sum`, `ago`, `all`, `any`, `append`, `atoi`, `b32dec`, `b32enc`, `b64dec`, `b64enc`, `base`, `bcrypt`, `biggest`, `camelcase`, `cat`, `ceil`, `chunk`, `clean`, `coalesce`, `compact`, `concat`, `contains`, `date`, `date_in_zone`, `date_modify`, `dateInZone`, `dateModify`, `deepCopy`, `deepEqual`, `default`, `dict`, `dig`, `dir`, `div`, `divf`, `duration`, `durationRound`, `empty`, `ext`, `fail`, `first`, `float64`, `floor`, `fromJson`, `genPrivateKey`, `get`, `has`, `hasKey`, `hasPrefix`, `hasSuffix`, `htmlDate`, `htmlDateInZone`, `indent`, `initial`, `initials`, `int`, `int64`, `isAbs`, `join`, `kebabcase`, `keys`, `kindIs`, `kindOf`, `last`, `list`, `lower`, `max`, `maxf`, `merge`, `mergeOverwrite`, `min`, `minf`, `mod`, `mul`, `mulf`, `must_date_modify`, `mustAppend`, `mustChunk`, `mustCompact`, `mustDateModify`, `mustDeepCopy`, `mustFirst`, `mustFromJson`, `mustHas`, `mustInitial`, `mustLast`, `mustMerge`, `mustMergeOverwrite`, `mustPrepend`, `mustRegexFind`, `mustRegexFindAll`, `mustRegexMatch`, `mustRegexReplaceAll`, `mustRegexReplaceAllLiteral`, `mustRegexSplit`, `mustRest`, `mustReverse`, `mustSlice`, `mustToDate`, `mustToJson`, `mustToPrettyJson`, `mustToRawJson`, `mustUniq`, `mustWithout`, `nindent`, `nospace`, `now`, `omit`, `osBase`, `osClean`, `osDir`, `osExt`, `osIsAbs`, `pick`, `pluck`, `plural`, `prepend`, `quote`, `randAlpha`, `randAlphaNum`, `randAscii`, `randInt`, `randNumeric`, `regexFind`, `regexFindAll`, `regexMatch`, `regexQuoteMeta`, `regexReplaceAll`, `regexReplaceAllLiteral`, `regexSplit`, `repeat`, `replace`, `rest`, `reverse`, `round`, `semver`, `semverCompare`, `seq`, `set`, `sha1sum`, `sha256sum`, `sha512sum`, `shuffle`, `slice`, `snakecase`, `sortAlpha`, `split`, `splitList`, `splitn`, `squote`, `sub`, `subf`, `substr`, `swapcase`, `ternary`, `title`, `toDate`, `toDecimal`, `toJson`, `toPrettyJson`, `toRawJson`, `toString`, `toStrings`, `trim`, `trimAll`, `trimPrefix`, `trimSuffix`, `trunc`, `tuple`, `typeIs`, `typeIsLike`, `typeOf`, `uniq`, `unixEpoch`, `unset`, `until`, `untilStep`, `untitle`, `upper`, `urlJoin`, `urlParse`, `uuidv4`, `values`, `without`, `wrap`, `wrapWith`.

`abbrevboth` counts UTF-8 bytes for both offset and width, including the ellipses. If the cut splits a multibyte character, use `b64enc` to preserve the bytes or `quote` to see byte escapes. Bare text renders undecodable bytes as `%HH`. `splitn` returns a map keyed by `_0`, `_1`, and so on. A positive count limits the number of fields and keeps the remaining text in the last field. Zero returns an empty map; a negative count is unlimited. An empty separator splits at Unicode code points. Both helpers take `int` bounds. Convert an `int64` result with `int` before use, even if stored in a variable or map.

`mustFromJson` decodes objects, arrays, scalars and `null`. Malformed JSON fails rendering. `mustToPrettyJson` indents by two spaces and escapes HTML-sensitive characters. `mustToRawJson` produces compact JSON with literal `<`, `>` and `&`. Both fail rendering on values that JSON cannot represent, such as non-finite numbers.

For `urlParse` and `urlJoin`, percent escapes carry bytes, not necessarily valid UTF-8. The Helm CLI v4.2.2 fixture checks paths, fragments, userinfo and accepted host names, including mixed Unicode and invalid bytes. For example, `http://x/%FF` rejoins as `http://x/%FF`, while a literal percent in `http://x/%25FF` stays escaped. The query remains raw, userinfo is re-escaped, and malformed escapes in decoded components still fail.

Use `quote` on a decoded path, host or fragment for Go-style `\xff` escapes, or `b64enc` for the original bytes. `Render()` returns a .NET string: bare fields keep invalid bytes as `%HH`, not raw binary. This text projection can look identical to a literal percent sequence. Pass the parsed field directly to `urlJoin` rather than converting it to text first. JSON serialization and `toYaml` keep fields as strings but replace each invalid byte with `U+FFFD`, even inside a URL dictionary or list. Byte preservation does not extend to arbitrary string transformations.

`toDate` and `mustToDate` parse Go reference layouts such as `2006-01-02`. On a parse failure, `toDate` returns Go’s zero time (January 1, year 1 UTC) and `mustToDate` stops rendering. `htmlDate` uses local time; `htmlDateInZone` takes the zone last and falls back to UTC for unknown zones. `ago` rounds elapsed time to seconds and keeps total hours. `DateFunctionCases` compares fixed dates, nanoseconds, offsets, day boundaries and errors with Helm CLI v4.2.2 and bounds relative ages. Zone rules depend on the host. For `MST` in a layout, HelmSharp recognizes a limited set of modern abbreviations in the local zone, including CET/CEST in Berlin and EST/EDT in New York. It uses the named offset even out of season, then displays the instant in the active local zone. An unknown abbreviation retains its name with zero offset. Zones without a mapped label use a numeric offset when formatted. Historical names and uncommon layouts may differ from Helm.

`dateModify` and `date_modify` take a signed duration followed by a time. Combine `h`, `m`, `s`, `ms`, `us` (also `µs` or `μs`) and `ns`, as in `-1h30m`. Invalid durations such as `1d` leave the time unchanged; `mustDateModify` and `must_date_modify` instead stop rendering. `date_in_zone` takes a Go layout, a time or Unix seconds, then a zone. An unknown zone falls back to UTC. The Helm CLI v4.2.2 probes check elapsed time across clock changes: in New York on March 10, 2024, one hour after 01:30 EST is 03:30 EDT.

### Unsupported (15)

`buildCustomCert`, `decryptAES`, `derivePassword`, `encryptAES`, `genCA`, `genCAWithKey`, `genSelfSignedCert`, `genSelfSignedCertWithKey`, `genSignedCert`, `genSignedCertWithKey`, `getHostByName`, `hello`, `htpasswd`, `randBytes`, `trimall`.

### Intentionally excluded by Helm (2)

`env`, `expandenv`. Helm removes both from `sprig.TxtFuncMap()`; rejecting them prevents chart rendering from depending on the host process environment. The `environment-function-exclusion` fixture verifies Helm CLI rejection and the managed renderer's actionable diagnostic.

## Go `text/template` built-ins

The following names are available independently of Helm's `FuncMap`. Native template actions such as `if`, `range`, `template`, and `with` are syntax rather than functions and are outside this list.

### Supported (14)

`and`, `eq`, `ge`, `gt`, `index`, `le`, `len`, `lt`, `ne`, `not`, `or`, `print`, `printf`, `println`.

### Unsupported (4)

`call`, `html`, `js`, `urlquery`.

## Helm-only additions

### Supported (11)

`fromJsonArray`, `fromToml`, `fromYaml`, `fromYamlArray`, `include`, `lookup`, `required`, `toToml`, `toYaml`, `toYamlPretty`, `tpl`.

`HelmHelperCases` checks all eleven names in 123 focused cases against Helm CLI v4.2.2. These cover TOML conversion, YAML mappings and lists, required values (including missing and empty strings), and `tpl` with release scope, a piped result and a nested error. For `lookup`, the CLI uses client-only rendering, an empty kubeconfig and Kubernetes v1.29.0 capabilities. A missing ConfigMap must produce an empty map; this is not a live cluster test.

`fromToml` takes a string and returns case-sensitive template maps and lists. Offset timestamps retain their offset. Local values use [the fixed local offset used by Helm](https://github.com/BurntSushi/toml/blob/v1.6.0/internal/tz.go). `toToml` sorts ordinary keys before sections and arrays of tables, indents by two spaces and preserves the final newline. A nil array element returns error text; a nil root fails rendering.

Of 44 TOML probes, 36 compare outputs or failures. Six compare shapes: two error maps and four unquoted timestamps produced with `now`. Two record differences: malformed input returns a fixed diagnostic rather than echoing the source, and Helm preserves all nine fractional digits in a timestamp while the managed parser truncates the fraction to seven digits. Parsing is in memory only, with an input limit of 65,536 UTF-16 code units and a depth limit of 32. Encoding stops with error text at the depth limit or when more than 16,384 collection members or 262,144 output code units are required.

Engine references [Tomlyn 2.11.2](https://www.nuget.org/packages/Tomlyn/2.11.2) separately through NuGet for validation and parsing. The assembly is not bundled. Tomlyn is copyright © 2019–2026 Alexandre Mutel. Binary redistributors must reproduce the copyright, conditions and disclaimer in the [BSD-2-Clause license](https://github.com/xoofx/Tomlyn/blob/2.11.2/license.txt).

Both array decoders take strings. A scalar, a map or malformed input returns a list containing one diagnostic rather than stopping rendering. The result of `fromJsonArray "null"` has length zero but serializes back to `null`; `fromYamlArray "null"` and empty YAML return `[]`. YAML reads only the first document. Detailed error wording can vary between parsers.

`toYamlPretty` indents lists under mapping keys by two spaces. It removes only the encoder's final newline, preserving line breaks inside literal text. A null argument produces `null`; an encoding failure produces an empty string. Wrong argument counts and errors evaluating an argument still fail rendering. Use `toYaml` to retain its existing list layout.

The pretty encoder writes timestamps and non-finite numbers as YAML scalars. The existing `float64` conversion accepts `"NaN"`, `"+Infinity"` and `"-Infinity"`; the shorter `"+Inf"` and `"-Inf"` become zero before encoding.

Like Helm v4.2.2, `toYamlPretty (dict "<<" "literal")` emits `<<: literal` and `toYamlPretty (float64 "1")` emits `1`. This matches the rendered text, not a type-preserving round trip: a reader may interpret `<<` as a merge key or `1` as an integer. One pretty-YAML probe records a difference: for `0.00001` and `1000000` as floating-point inputs, Helm writes `1e-05` and `1e+06`; HelmSharp writes `1E-05` and `1000000`.

`include` preserves the helper's rendered whitespace. Trim markers act on adjacent template text, not values produced by actions. The probes compare exact strings, explicit trimming and missing-template errors. If a chart relied on implicit trimming, pipe the result through `trim` explicitly.

### Unsupported (2)

`mustToToml`, `mustToYaml`.

## HelmSharp renderer-only extension

### Supported (1)

`mustSortAlpha`. This is not part of Helm v4.2.2 or Sprig v3.3.0; HelmSharp retains it as a documented extension of its managed template surface. It is included in the complete renderer inventory and excluded from upstream Helm compatibility claims.

## Follow-up implementation groups

The implementation issues below cover 12 of the 21 unsupported names:

| Scope | Issues | Names |
| --- | --- | ---: |
| Random bytes, passwords, encryption and certificates | #352–#356 | 12 |

Nine names have **no explicit implementation owner** in #338–#356. These are candidates for separate decisions, not additions to existing issue scopes:

- Serialization (#212): `mustToToml` and `mustToYaml`. The ordinary helpers do not cover strict encoding.
- Strings (#211): decide whether to accept the deprecated `trimall` spelling.
- Other Sprig names: `hello` and `getHostByName`. For the latter, distinguish Helm's DNS-disabled result from actual network access.
- Go built-ins: `call`, `html`, `js` and `urlquery`.

Issue #214 tracks direct Helm CLI parity coverage for supported functions.

Each implementation issue must add normal, pipeline, and failure semantics to the Helm CLI parity suite. Any intentional divergence must update this matrix and retain the path-aware diagnostic contract.
