import type { CommentDto, FindingDto } from './api/types'
import { findingId } from './findingId'
import { SeverityLabel } from './SeverityLabel'

export function FindingsList({ findings, comments }: { findings: FindingDto[]; comments: CommentDto[] }) {
  const files = [...new Set(findings.map(f => f.path))]
  const commented = new Set(comments.map(findingId))

  return (
    <nav className="findings" aria-label="Findings">
      <h2>
        {findings.length} {findings.length === 1 ? 'finding' : 'findings'} in {files.length} {files.length === 1 ? 'file' : 'files'}
      </h2>
      {files.map(path => (
        <section key={path}>
          <h3 title={path}>{path.split('/').at(-1)}</h3>
          <ul>
            {findings.filter(f => f.path === path).map(f => {
              const id = findingId(f)
              const text = <><span>Line {f.line}</span> <code>{f.ruleId}</code>{' '}
                <SeverityLabel severity={f.severity} /></>
              return (
                <li key={id}>
                  {commented.has(id)
                    ? <a className="finding" href={`#${encodeURIComponent(id)}`}>{text}</a>
                    : <span className="finding">{text}</span>}
                </li>
              )
            })}
          </ul>
        </section>
      ))}
    </nav>
  )
}
