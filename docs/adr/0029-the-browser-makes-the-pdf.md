# ADR 0029: The browser makes the PDF

Status: accepted (2026-12-27)

## Context

A company wants to take the result of a candidate into a meeting, or keep it with the application. That needs one document which is complete, looks good on paper and says only what its readers should know.

## Decision

**The report is a page, and the browser prints it.** Every browser can save a print as a PDF. So there is no second program that draws documents, no queue for them, and no file on the server that somebody has to protect and delete.

**The author chooses what it contains:** name and email address, the comparison with others, points per skill, answers with their code, opinions of the team, and the decision. The choice stands in the address, so a team can keep a bookmark for its usual report. Only what is left out stands there, so a part that comes later is visible at first.

**Private notes are never in it,** not even as a choice. No other page prints them either.

**Hints are not in it.** What Caliber noted while the candidate worked, and similar solutions, prove nothing (ADR 0025 and 0026). On a screen the explanation stands next to them. A sheet of paper gets passed on without it.

**The rule of independent judgement holds here too** (ADR 0028). Whoever has not handed in a scorecard gets a report that says how many opinions there are, and nothing more.

**Everything is loaded before the report appears.** A report that looks finished but lacks the last solution would be worse than an error message.

**Code is printed in full.** The editor only draws the lines that are visible on the screen, so the report has a simple display of its own, with the same colours, line numbers and wrapped lines.

**Paper is light.** The report uses the light theme on the screen as well, also when the rest of the page is dark, so nobody is surprised by the print. All other pages change to the light theme while they are printed.

## Decided against

- A PDF from the api. It would need a library or a hidden browser on the server, with fonts, memory and updates, for something that every computer can do already.
- A link that shows the report without signing in. That is a door to personal data, and a PDF in the usual mail of the company does the same job.
- A report for the candidate with a text of its own. Candidates have their own page, and what a company tells them about a decision is its job.

## Consequences

- The browser decides about its own header and footer. Whoever does not want the address on the paper switches them off in the window for printing.
- A saved PDF is a copy that Caliber does not know. It cannot delete it when the data of the candidate is deleted, so the company has to.
- Without a name the report is not anonymous for sure. Comments, reasons and code can contain it, and the page says so.
- Numbers of pages appear in browsers that know margin boxes, and are missing in others.
