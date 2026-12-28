import { Link, Route, Routes } from 'react-router';

import { AppHeader } from './components/AppHeader';
import { LazyPage } from './components/LazyPage';
import { AssessmentsPage } from './pages/AssessmentsPage';
import { AttemptLoader } from './pages/AttemptLoader';
import { AttemptsPage } from './pages/AttemptsPage';
import { HomePage } from './pages/HomePage';
import { InvitationPage } from './pages/InvitationPage';
import { JoinPage } from './pages/JoinPage';
import { LoginPage } from './pages/LoginPage';
import { NotFoundPage } from './pages/NotFoundPage';
import { RegisterPage } from './pages/RegisterPage';
import { TrialPage } from './pages/TrialPage';
import { VerdictsPage } from './pages/VerdictsPage';
import { RequireRole } from './session/RequireRole';
import { SessionProvider } from './session/SessionProvider';

/** Candidates never need the pages for recruiters and Admins, so each of these is loaded when somebody opens it. */
const loadAssessment = async () => (await import('./pages/AssessmentPage')).AssessmentPage;
const loadAssessmentForm = async () => (await import('./pages/AssessmentFormPage')).AssessmentFormPage;
const loadAddQuestions = async () => (await import('./pages/AddQuestionsPage')).AddQuestionsPage;
const loadRanking = async () => (await import('./pages/RankingPage')).RankingPage;
const loadCompare = async () => (await import('./pages/ComparePage')).ComparePage;
const loadReport = async () => (await import('./pages/ReportPage')).ReportPage;
const loadSimilarity = async () => (await import('./pages/SimilarityPage')).SimilarityPage;
const loadQuestionTests = async () => (await import('./pages/QuestionTestsPage')).QuestionTestsPage;
const loadCandidateResult = async () => (await import('./pages/CandidateResultPage')).CandidateResultPage;
const loadQuestions = async () => (await import('./pages/QuestionsPage')).QuestionsPage;
const loadQuestion = async () => (await import('./pages/QuestionPage')).QuestionPage;
const loadQuestionForm = async () => (await import('./pages/QuestionFormPage')).QuestionFormPage;
const loadColleagues = async () => (await import('./pages/ColleaguesPage')).ColleaguesPage;
const loadCompanies = async () => (await import('./pages/CompaniesPage')).CompaniesPage;
const loadCompany = async () => (await import('./pages/CompanyPage')).CompanyPage;
const loadLanguages = async () => (await import('./pages/LanguagesPage')).LanguagesPage;

/** Every address of the application, and the frame around the pages. */
export function App() {
  return (
    <SessionProvider>
      <div className="flex min-h-dvh flex-col print:block print:min-h-0">
        {/* Lets keyboard users jump over the navigation. */}
        <a
          href="#content"
          className="sr-only focus:not-sr-only focus:absolute focus:top-2 focus:left-2 focus:bg-surface focus:p-2"
        >
          Skip to content
        </a>
        <AppHeader />
        <main id="content" className="mx-auto w-full max-w-6xl grow px-4 py-10 sm:px-8 print:max-w-none print:p-0">
          <Routes>
            <Route path="/" element={<HomePage />} />
            <Route path="/login" element={<LoginPage />} />
            <Route path="/register" element={<RegisterPage />} />
            <Route path="/join" element={<JoinPage />} />
            <Route path="/invitation" element={<InvitationPage />} />
            <Route element={<RequireRole only={['Candidate']} />}>
              <Route path="/attempts" element={<AttemptsPage />} />
              <Route path="/attempts/:id" element={<AttemptLoader />} />
              <Route path="/attempts/:id/practice" element={<AttemptLoader />} />
              <Route path="/attempts/:id/questions/:position" element={<AttemptLoader />} />
              <Route path="/attempts/:id/hand-in" element={<AttemptLoader />} />
            </Route>
            <Route element={<RequireRole only={['Recruiter']} />}>
              <Route path="/assessments" element={<AssessmentsPage />} />
              <Route path="/assessments/new" element={<LazyPage load={loadAssessmentForm} />} />
              <Route path="/assessments/:id" element={<LazyPage load={loadAssessment} />} />
              <Route path="/assessments/:id/settings" element={<LazyPage load={loadAssessmentForm} />} />
              <Route path="/assessments/:id/add" element={<LazyPage load={loadAddQuestions} />} />
              <Route path="/assessments/:id/questions/:questionId/tests" element={<LazyPage load={loadQuestionTests} />} />
              <Route path="/assessments/:id/results" element={<LazyPage load={loadRanking} />} />
              <Route path="/assessments/:id/results/:attemptId" element={<LazyPage load={loadCandidateResult} />} />
              <Route path="/assessments/:id/results/:attemptId/report" element={<LazyPage load={loadReport} />} />
              <Route path="/assessments/:id/compare" element={<LazyPage load={loadCompare} />} />
              <Route path="/assessments/:id/similar" element={<LazyPage load={loadSimilarity} />} />
              <Route path="/colleagues" element={<LazyPage load={loadColleagues} />} />
            </Route>
            <Route element={<RequireRole only={['Admin']} />}>
              <Route path="/companies" element={<LazyPage load={loadCompanies} />} />
              <Route path="/companies/:id" element={<LazyPage load={loadCompany} />} />
              <Route path="/languages" element={<LazyPage load={loadLanguages} />} />
            </Route>
            <Route element={<RequireRole only={['Recruiter', 'Admin']} />}>
              <Route path="/questions" element={<LazyPage load={loadQuestions} />} />
              <Route path="/questions/new/:kind" element={<LazyPage load={loadQuestionForm} />} />
              <Route path="/questions/:id" element={<LazyPage load={loadQuestion} />} />
              <Route path="/questions/:id/edit" element={<LazyPage load={loadQuestionForm} />} />
            </Route>
            <Route path="/trial" element={<TrialPage />} />
            <Route path="/verdicts" element={<VerdictsPage />} />
            <Route path="*" element={<NotFoundPage />} />
          </Routes>
        </main>
        <footer className="border-t border-line text-sm text-muted print:hidden">
          <nav aria-label="Reference" className="mx-auto flex max-w-6xl flex-wrap gap-6 px-4 py-4 sm:px-8">
            <Link to="/verdicts" className="hover:text-ink">
              What the verdicts mean
            </Link>
            <Link to="/trial" className="hover:text-ink">
              Trial of the sandbox
            </Link>
          </nav>
        </footer>
      </div>
    </SessionProvider>
  );
}
