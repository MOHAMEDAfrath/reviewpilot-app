import { Link } from 'react-router'
import { ExampleReview } from './ExampleReview'
import { GitHubIcon } from './GitHubIcon'
import { Step } from './Step'
import './login.css'

export function LoginPage() {
  return (
    <>
      <section className="hero">
        <div>
          <h1>Code reviews for C# pull requests</h1>
          <p className="lead">
            ReviewPilot finds real problems with Roslyn, explains them in plain English, and suggests a fix you can
            commit in one click.
          </p>
          <div className="hero-actions">
            <a className="button light" href="/api/auth/login"><GitHubIcon />Sign in with GitHub</a>
            <Link className="button outline" to="/reviews">See the demo</Link>
          </div>
          <p className="small">Free. It only comments, and never approves or blocks a pull request.</p>
        </div>
        <ExampleReview />
      </section>

      <section className="how" id="how">
        <h2>From pull request to review</h2>
        <ol className="steps">
          <Step title="You open a pull request">
            GitHub tells ReviewPilot, which reads the C# files you changed. Your code is never built or run.
          </Step>
          <Step title="Roslyn finds the problems">
            92 rules check for things like SQL injection, hardcoded passwords, null references and async mistakes.
          </Step>
          <Step title="Gemini explains them">
            Every comment must match something Roslyn found, or it is thrown away before it reaches you.
          </Step>
        </ol>
        {/* From the eval scorecard, eval/results/baseline.json. Update both together. */}
        <div className="proof">
          <p><b>Tested on code with planted bugs</b> Each suggested fix is checked by running Roslyn again. One that fails is never posted.</p>
          <p><strong>22 of 22</strong> bugs found</p>
          <p><strong>17 of 17</strong> fixes that worked</p>
        </div>
      </section>
    </>
  )
}
