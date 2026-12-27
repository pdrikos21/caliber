import { useMatch, useParams } from 'react-router';

import { LoadedContent } from '../components/LoadedContent';
import { useAttempt } from '../hooks/useAttempt';
import { AttemptOver } from './AttemptOver';
import { Practice } from './Practice';
import { StartAttempt } from './StartAttempt';
import { Workspace } from './Workspace';

/** One assessment of a candidate, from the start to the end. What it shows depends on where the attempt is. */
export function AttemptPage() {
  const { id = '' } = useParams();
  const isPractising = useMatch('/attempts/:id/practice') !== null;
  const { attempt, reload, refresh, start, closeQuestion, finish } = useAttempt(id);
  return (
    <LoadedContent content={attempt} reload={reload}>
      {(current) => {
        switch (current.status) {
          case 'Waiting':
            // Without a practice, the address simply leads to the page with the start button.
            return isPractising && current.offersPractice ? (
              <Practice attempt={current} />
            ) : (
              <StartAttempt attempt={current} onStart={start} />
            );
          case 'Running':
            return (
              <Workspace attempt={current} onRefresh={refresh} onCloseQuestion={closeQuestion} onFinish={finish} />
            );
          default:
            return <AttemptOver attempt={current} />;
        }
      }}
    </LoadedContent>
  );
}
