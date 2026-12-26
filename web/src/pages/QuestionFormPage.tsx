import { useCallback } from 'react';
import { useParams, useSearchParams } from 'react-router';

import type { AuthoredQuestion, CatalogueLanguage } from '../api/types';
import { LoadedContent } from '../components/LoadedContent';
import { kindOf } from '../domain/questions';
import { useLoad } from '../hooks/useLoad';
import { useSession } from '../session/session';
import { NotFoundPage } from './NotFoundPage';
import { QuestionEditor } from './QuestionEditor';

/** Loads what the form needs: the catalogue, and the question that is changed or copied. */
export function QuestionFormPage() {
  const { id, kind } = useParams();
  const [params] = useSearchParams();
  const { api } = useSession();
  const sourceId = id ?? params.get('from');
  const load = useCallback(
    () =>
      Promise.all([
        api.send<CatalogueLanguage[]>('GET', 'languages'),
        sourceId ? api.send<AuthoredQuestion>('GET', `problems/${sourceId}`) : null,
      ]),
    [api, sourceId],
  );
  const [content, reload] = useLoad(load);

  return (
    <LoadedContent content={content} reload={reload}>
      {([languages, source]) => {
        const form = source?.kind ?? kindOf(kind);
        return form ? (
          <QuestionEditor
            // Another question is another form, with nothing left of the last one.
            key={`${id} ${sourceId} ${form}`}
            kind={form}
            source={source}
            isCopy={!id}
            languages={languages.filter((language) => language.isEnabled && language.kind === form)}
          />
        ) : (
          <NotFoundPage />
        );
      }}
    </LoadedContent>
  );
}
