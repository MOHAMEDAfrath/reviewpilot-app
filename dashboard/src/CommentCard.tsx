import type { CommentDto } from './api/types'
import { CopyButton } from './CopyButton'
import { findingId } from './findingId'
import { SeverityLabel } from './SeverityLabel'

export function CommentCard({ comment }: { comment: CommentDto }) {
  return (
    <article className="comment card" id={findingId(comment)}>
      <header>
        <h3>{comment.ruleId}</h3>
        <code>{comment.path}:{comment.line}</code>
        <SeverityLabel severity={comment.severity} />
      </header>
      <p>{comment.body}</p>
      {comment.docsUrl && (
        <a className="learn-more" href={comment.docsUrl} aria-label={`Learn more about ${comment.ruleId}`}>
          Learn more
        </a>
      )}
      {comment.suggestion && (
        <div className="fix">
          <div className="fix-bar">
            <span>Replace line {comment.line} with</span>
            <CopyButton text={comment.suggestion} />
          </div>
          <pre><code>{comment.suggestion}</code></pre>
        </div>
      )}
    </article>
  )
}
