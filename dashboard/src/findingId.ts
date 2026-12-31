/** Names a comment on the page, so a link in the findings list can jump to it. */
export function findingId(finding: { path: string; line: number; ruleId: string }): string {
  return `${finding.path}:${finding.line}:${finding.ruleId}`
}
