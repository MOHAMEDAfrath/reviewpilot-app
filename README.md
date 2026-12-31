# ReviewPilot

[![CI](https://github.com/MOHAMEDAfrath/reviewpilot-app/actions/workflows/ci.yml/badge.svg)](https://github.com/MOHAMEDAfrath/reviewpilot-app/actions/workflows/ci.yml)

ReviewPilot is a GitHub App that reviews C# pull requests. Roslyn, the .NET compiler platform,
finds the issues in the changed lines, and Gemini explains each one in plain English, with a
one-click fix where a single line is enough.

I built it to learn how to use an LLM in a product without having to trust everything it says.

- **Live demo:** [the dashboard, no sign-in needed](https://reviewpilot-dashboard.afrathismath.workers.dev/reviews)
- **See a real review:** [pull request #11 on the test repo](https://github.com/MOHAMEDAfrath/reviewpilot-test/pull/11)
- **Install it on your repo:** [GitHub App page](https://github.com/apps/reviewpilot-afrath/installations/new)

## How it works

```mermaid
flowchart LR
    PR[Pull request opened<br/>or new push] -->|webhook| API[ASP.NET Core API]
    API -->|202, then a queue| Worker[Background worker]
    Worker --> Roslyn[Roslyn analyzers<br/>find the issues]
    Roslyn --> Gemini[Gemini<br/>explains them]
    Gemini --> Check[Validator<br/>drops comments Roslyn can't<br/>confirm and fixes that fail]
    Check --> Review[Review on GitHub]
    Check --> DB[(PostgreSQL)]
    DB --> Dashboard[React dashboard]
```

**Roslyn decides what is wrong; the AI only explains it.** Every comment must match a real
finding (same file, line and rule), or it is thrown away before it reaches GitHub. So the
model can word something badly, but it can't add a comment about an issue Roslyn didn't report.

It checks 92 rules: 68 built-in .NET ones (CA), 11 compiler warnings (CS) and 13 of my own (RP). Each rule has a fixed severity,
set in the code and not by the AI, so the same problem always gets the same level.

| Severity | Finds | Rules |
|---|---|---|
| Critical | SQL injection, in ADO.NET, EF Core and Dapper | CA2100, RP0009 |
| Critical | passwords, API keys and encryption keys in the code | RP0003, CA5390 |
| Critical | unsafe deserialization, which lets attackers run code | CA2300, RP0013 |
| Critical | certificate or token checks that always pass | RP0010, CA5405 |
| Critical | broken cryptography, unsafe zip extraction, programs started with user input | CA5351, CA5389, CA3006 |
| High | lost errors: an empty `catch`, `async void`, a missing `await` | RP0001, RP0002, RP0004, CS4014 |
| High | a possible null reference, such as `FirstOrDefault().Name` | RP0006 |
| High | wrong calculations and comparisons, such as `double x = 1 / 2` or `if (a = b)` | RP0007, CA2013, CA2018, CA2242, CS0472, CS0642, CS0652, CS0665, CS1718 |
| High | threading mistakes, such as a static `Dictionary` changed without a lock | RP0012, CA2012, CA2019, CA2025, CA2259 |
| High | secrets in the log | RP0008 |
| High | weak cryptography, old TLS versions and switched-off security checks | CA5350, CA5358, CA5364, CA5379, CA5380, CA5387, CA5397, CA5404, CA2350 |
| High | calls that always fail or return less than expected | CA2011, CA2014, CA2021, CA2022, CA2241, CA2247, CA2248, CA2261, CS0251 |
| Medium | objects that are never disposed | CA1001, CA2000, CA2213, CA2215 |
| Medium | blocking or uncancellable async code | RP0005, CA1849, CA2016, CA2024, CA2027 |
| Medium | lost stack traces and misplaced exceptions | CA2200, CA2219, CA1065 |
| Medium | cookies sent without HTTPS | RP0011 |
| Medium | code that does nothing or not what it says | CA1069, CA1806, CA1851, CA2002, CA2214, CA2244, CA2245, CA2246, CA2264, CA2265, CS0162, CS0659, CS1717, CS8509 |
| Medium | logging templates that don't match their values | CA2017, CA2023 |
| Low | slow or unnecessary work, such as `Count() > 0` | CA1827, CA1828, CA1829, CA1841, CA1853, CA1854, CA1864, CA1868, CA1869, CA1871, CA2028 |
| Low | unclear exceptions and logging | CA2201, CA2208, CA2254 |

## Measuring the AI

`eval/` holds small C# files with planted bugs, plus clean code that must get no comments. A
runner sends each one through Roslyn and Gemini, and code (not another model) does the scoring.

| Check on the prompt in use | Score |
|---|---|
| Planted bugs found by Roslyn | 22/22 |
| Every finding explained, with the exact file, line and rule | 22/22 |
| A fix is suggested wherever one line is enough | 17/17 |
| Suggested fix makes the finding go away and still compiles | 17/17 |
| Comment is short and in its own words | 22/22 |

These are small cases, and I improved the prompt with them, so expect less on real code.

**The app runs the same check on every fix before posting it.** If a fix fails, the comment is posted
without it. Rules that need several lines, or a decision by the developer, never get a suggested fix:
a fixed list in C# decides that, not the AI.

**Why the list exists:** a real pull request got no fix for `FirstOrDefault().Customer`. Telling Gemini
when it may skip a fix made it skip easy ones. Telling it to always try made it guess, and three wrong
fixes passed the check. Now Gemini always tries, and code decides what is posted.

**One feature I built, measured and left out:** letting Gemini add design suggestions of its own.
In the last two test runs it caught one of two planted design problems, most of its extra
suggestions weren't useful, and the Roslyn fixes became less reliable (9/9, then 8/9).

## Design decisions

- **Pull request code is never built or run.** It is untrusted, so Roslyn only analyses the text of the changed files.
- **Private repositories are skipped.** Google may use free-tier prompts, so only public code is sent to Gemini.
- **Gemini sees as little as possible.** Only the changes in C# files are sent, and passwords and keys in them are replaced with `***` first. Secrets are recognised by name or in a connection string, so this lowers the risk but can miss some.
- **Text from a pull request is data, not instructions.** The prompt says so, and the validator limits what a trick could achieve.
- **It only comments.** It never approves or blocks a pull request.
- **You only see your own reviews.** The API checks this for every request, and answers 404 for anyone else's review.
- **The GitHub token is thrown away after sign-in.** It is used once, to ask who you are. After that, an `HttpOnly` cookie does the job.
- **At most one Gemini call per review,** repeated only if Gemini is busy or doesn't answer, to stay within the free quota.
- **A review doesn't depend on the AI.** If Gemini fails after the retries, Roslyn's own messages are posted, without suggested fixes.
- **You can check the source.** Every comment links to an official page about the problem, from Microsoft or OWASP. The links are fixed in the code, so the AI can't invent one.

## Good to know before you install it

- It reviews C# files when a pull request is **opened**, and after each **push** only the lines that are new since the last review. If it finds nothing in them, it writes no review.
- After a push it also says what is **fixed**, for example "2 of 3 reported issues are fixed", without using the AI. "Fixed" means that Roslyn no longer finds the issue. It says this once, not after every push. The dashboard shows it too, for example "All fixed".
- A rebase or force push isn't reviewed, because old and new lines can't be told apart. Normal pushes after it are.
- A review has at most 20 comments, and the most serious findings are kept.
- It sees only the changed files, so it can miss problems that depend on the rest of the project.
- Each account gets 10 reviews a day, and there are 50 a day for everyone together. When the limit is reached, ReviewPilot says so on the pull request, at most once a day. The count starts again at 00:00 UTC.
- It runs on free hosting that sleeps when idle, so the first pull request after a quiet period gets its review a little later. When the app wakes up, it asks GitHub to resend any webhook it missed, and it never reviews the same commit twice.
- Sign in to the dashboard with GitHub to see the reviews of your own repos. Repos that belong to an organisation are reviewed too, but don't show in the dashboard yet.

## Built with

C# and ASP.NET Core (.NET 10), Roslyn, Microsoft.Extensions.AI with Gemini, Polly, Octokit,
EF Core and PostgreSQL, React and TypeScript (Vite), xUnit and Moq, Vitest, Docker and GitHub Actions.
The API runs on Render, the database on Neon and the dashboard on Cloudflare.

## Run it locally

**Just the dashboard, with made-up reviews** (needs Node 24):

```
cd dashboard
npm ci
npm run dev:sample
```

**Everything** (needs the .NET 10 SDK, PostgreSQL, a Gemini API key and your own GitHub App):

1. Create a GitHub App with *Contents: read* and *Pull requests: read and write*, subscribed to
   the *Pull request* event. Its webhook needs a public address that forwards to port 5224, such
   as a dev tunnel, followed by `/webhooks/github`. For sign-in, add the redirect URI (callback
   URL) `http://localhost:5173/api/auth/callback` and generate a client secret.
2. Store the settings outside the repo (PowerShell):

   ```
   cd src/ReviewPilot.Api
   dotnet user-secrets set "GitHub:ClientId" "..."
   dotnet user-secrets set "GitHub:ClientSecret" "..."
   dotnet user-secrets set "GitHub:WebhookSecret" "..."
   @{ "GitHub:PrivateKey" = [IO.File]::ReadAllText("C:\path\to\key.pem") } | ConvertTo-Json | dotnet user-secrets set
   dotnet user-secrets set "Gemini:ApiKey" "..."
   dotnet user-secrets set "ConnectionStrings:ReviewPilot" "Host=localhost;Database=reviewpilot;Username=...;Password=..."
   ```
3. From the repo root, create the tables and start the API:

   ```
   dotnet tool restore
   dotnet ef database update --project src/ReviewPilot.Api
   dotnet run --project src/ReviewPilot.Api --launch-profile http
   ```
4. In another terminal: `cd dashboard`, `npm ci`, `npm run dev`.

**Tests:** `dotnet test` in the repo root and `npm test` in `dashboard`. Tests that need
PostgreSQL are skipped if there is no connection string.

**Eval:** `dotnet run --project eval/ReviewPilot.Eval` (uses your Gemini quota).
