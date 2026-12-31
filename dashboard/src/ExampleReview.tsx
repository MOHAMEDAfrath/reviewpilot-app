import { Logo } from './Logo'

const code = [
  { line: 54, text: 'catch (PaymentException ex)' },
  { line: 55, text: '{' },
  { line: 56, text: '    _logger.LogError(ex, "Payment failed");' },
  { line: 57, text: '    throw ex;', problem: true },
  { line: 58, text: '}' },
]

/** What a review looks like on GitHub: the code, the comment and the fix. Always the same example. */
export function ExampleReview() {
  return (
    <figure className="example" aria-label="Example of a review comment">
      <figcaption>src/Orders/OrderService.cs</figcaption>
      <pre className="example-code">
        {code.map(({ line, text, problem }) => (
          <span key={line} className={problem ? 'problem' : undefined}><i>{line}</i>{text}</span>
        ))}
      </pre>
      <div className="example-comment">
        <div className="example-author">
          <span className="example-avatar"><Logo /></span>
          <b>ReviewPilot</b>
          <code>CA2200</code>
        </div>
        <p>“throw ex;” makes the log point at this line instead of where the failure happened. A bare “throw;” keeps the original trace.</p>
        <pre className="example-fix">
          <span className="removed">-     throw ex;</span>
          <span className="added">+     throw;</span>
        </pre>
      </div>
    </figure>
  )
}
