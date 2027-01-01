# ReviewPilot

[![CI](https://github.com/MOHAMEDAfrath/reviewpilot-app/actions/workflows/ci.yml/badge.svg)](https://github.com/MOHAMEDAfrath/reviewpilot-app/actions/workflows/ci.yml)

ReviewPilot is a GitHub App that reviews C# pull requests. Open a pull request and it comments on
the lines that have a problem, explains why, and suggests a fix you can apply with one click when a
single line is enough.

![A ReviewPilot comment on a pull request: it explains that dividing two whole numbers makes every discount zero and suggests a one-line fix](docs/images/review.png)

I'm a .NET developer, and I built this to learn how to use an LLM in a real product. The question I
kept coming back to was how to get something useful out of a model without having to trust
everything it says.

My answer was to split the work. Roslyn, the .NET compiler platform, finds the problems. Gemini only
explains them.

**Have a look:**
[live dashboard](https://reviewpilot-dashboard.afrathismath.workers.dev/reviews) (no sign-in needed) ·
[a real review](https://github.com/MOHAMEDAfrath/bookshop-api/pull/3) ·
[install it on your repo](https://github.com/apps/reviewpilot-afrath/installations/new)

The app runs on free hosting that goes to sleep, so the first visit can take up to a minute.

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

Every comment from Gemini has to match something Roslyn found: same file, same line, same rule. If it
doesn't match, it never reaches GitHub. Gemini can still explain something badly, but it can't report
a problem that Roslyn didn't find.

Suggested fixes get checked too. Before posting one, the app puts it into the code and runs Roslyn
again. If the problem is still there, or the fix adds a compile error, you get the comment without the fix.

And if Gemini is down, you still get a review. It just uses Roslyn's own messages.

Each review is also saved, so you can look back at it in the dashboard. The ones in these pictures are
real reviews of [bookshop-api](https://github.com/MOHAMEDAfrath/bookshop-api/pulls), a small demo
project whose pull requests have bugs in them on purpose.

![The ReviewPilot dashboard, with totals, a chart of findings per review and a list of reviewed pull requests](docs/images/dashboard.png)

![A review in the dashboard: a summary, the list of findings with their severity, and each comment with its suggested fix](docs/images/review-page.png)

## What it looks for

There are 93 rules: 68 that come with .NET (CA), 11 compiler warnings (CS) and 14 custom ones (RP).
They cover things like SQL injection, passwords left in the code, swallowed exceptions, missing
`await`s and objects that are never disposed. The severity of each rule is set in the code, so the
same problem always gets the same level.

<details>
<summary>See all 93 rules</summary>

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
| Low | ignored errors while deleting a file | RP0014 |
| Low | unclear exceptions and logging | CA2201, CA2208, CA2254 |

</details>

## Does the AI part work?

I didn't want to judge that by reading a few comments and deciding they looked fine. So `eval/` has a
set of small C# files with bugs I planted, plus some clean code that should get no comments. Each
file goes through Roslyn and Gemini, and ordinary code scores the result.

| What is checked | Score |
|---|---|
| Roslyn finds the planted bugs | 22/22 |
| Every finding is explained, with the right file, line and rule | 22/22 |
| A fix is suggested where one line is enough | 17/17 |
| The fix removes the problem and still compiles | 17/17 |
| The comment is short and in its own words | 22/22 |

Don't read too much into the perfect scores. The cases are small, and I used the same ones to improve
the prompt. Real code is a harder test, so I tried that as well.

### On real code

I took real code from 30 open-source apps, chosen by rules I set before running anything, and opened
a pull request for each app. Rounds 1 and 2 used one commit per app, and round 3 used up to 20 whole
files. This is how the comments turned out:

| | New lines | Comments | Useful | Debatable | False alarms |
|---|---|---|---|---|---|
| Round 1, 10 apps | about 1,850 | 4 | 1 | 0 | 3 |
| Round 2, 10 other apps | about 1,350 | 1 | 0 | 0 | 1 |
| Round 3, 10 apps with a database | about 17,650 | 17 | 7 | 3 | 7 |

That was less flattering than the table above. Gemini explained every false alarm as if it were a real
problem, so the AI doesn't notice when Roslyn is wrong. After round 1, I fixed the causes of its false
alarms, and they didn't come back in round 2. The one from round 2 is fixed now too. In round 3, six of
the seven false alarms were empty `catch` blocks that were harmless or had a backup plan right after them.
I've since made that rule more careful, which removes two of them. The table keeps the original numbers.

The authors had already accepted this code, so there wasn't much to find. Still, I had Claude read
the round 2 changes before ReviewPilot saw them, and it found three small problems that ReviewPilot
then missed. For round 3 its list had 13 problems, and ReviewPilot found one: a database login written in
the code. It had no rule for 11 of the others. ReviewPilot knows common mistake patterns. It doesn't find
logic bugs.

The [code, the rules and the round 3 reviews](https://github.com/MOHAMEDAfrath/reviewpilot-unseen) are
public. The pull requests from rounds 1 and 2 are no longer online.

### What I learned

**Giving the model a way out backfired.** A real pull request got no fix for
`FirstOrDefault().Customer`, which is an easy one. When I told Gemini it could skip the hard cases, it
skipped easy ones too. When I told it to always try, it started guessing, and three wrong fixes got
past my checks. Now Gemini always tries, and a fixed list in C# says which rules never get a
suggested fix.

**A feature I liked didn't make it.** I let Gemini add design suggestions of its own. In the last two
test runs it caught one of two planted design problems, most of its other suggestions weren't useful,
and the normal fixes got less reliable (9/9, then 8/9). I left it out.

## Security and privacy

Pull requests come from strangers, so the app never builds or runs their code. Roslyn only reads the
text of the changed files. Anything written in a pull request is treated as data, not as instructions
for the AI, and the matching step limits what a prompt injection could do.

Google may use prompts sent to the free tier, so private repos are skipped completely. For public
ones, Gemini gets only the changes in C# files, with passwords and keys replaced by `***`. Secrets are
recognised by their name or in a connection string, so this can miss some.

When you sign in to the dashboard, you see only the reviews of your own repos. Your GitHub token is
used once, to ask GitHub who you are, and isn't kept.

## Before you install it

- **It only comments.** It never approves or blocks a pull request.
- **It reviews new lines only.** You get a review when you open a pull request. After a push, or when you reopen it, it looks at what changed since the last review. If it finds nothing, it writes no review.
- **It tells you what you fixed,** for example "2 of 3 reported issues are fixed". That means Roslyn no longer finds them.
- **It skips rebases and force pushes,** because it can't tell old lines from new ones. Normal pushes after that work again.
- **It can miss things.** It sees only the changed files, not the whole project.
- **There are limits.** A review has at most 20 comments, the most serious first. Each account gets 10 reviews a day, with 50 a day for everyone together, because we all share one free Gemini quota. The count starts again at 00:00 UTC.
- **The first review can be slow** if the app was asleep. When it wakes up, it asks GitHub to resend what it missed.
- **Organisation repos are reviewed, but don't show in the dashboard yet.**

Every comment also links to a page about the problem, from Microsoft or OWASP. Those links are fixed in
the code, so the AI can't make one up.

## Built with

- **API:** C#, ASP.NET Core (.NET 10), Roslyn, EF Core, PostgreSQL, Octokit, Polly
- **AI:** Gemini through Microsoft.Extensions.AI
- **Dashboard:** React and TypeScript with Vite
- **Tests and CI:** xUnit, Moq, Vitest, GitHub Actions
- **Hosting:** Render (API, in Docker), Neon (database), Cloudflare (dashboard)

## Run it locally

The quickest way to see something is the dashboard with made-up reviews. You only need Node 24:

```
cd dashboard
npm ci
npm run dev:sample
```

To run everything, you need the .NET 10 SDK, Node 24, PostgreSQL, a Gemini API key and your own GitHub App.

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
