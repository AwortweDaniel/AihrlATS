# ANSWERS.md — Part 3: Short Written Answers

---

## 1. Schema Question

### Table sketches

```sql

CREATE TABLE applications (
    id              UUID PRIMARY KEY,
    job_id          UUID NOT NULL REFERENCES jobs(id),
    candidate_name  VARCHAR(200) NOT NULL,
    candidate_email VARCHAR(200) NOT NULL,
    cover_letter    TEXT,
    stage           VARCHAR(20) NOT NULL DEFAULT 'applied',
    created_at      TIMESTAMPTZ NOT NULL,
    UNIQUE(job_id, candidate_email)           -- duplicate-apply rule
);
CREATE INDEX ix_applications_job_stage ON applications(job_id, stage);


CREATE TABLE application_notes (
    id              UUID PRIMARY KEY,
    application_id  UUID NOT NULL REFERENCES applications(id) ON DELETE CASCADE,
    type            VARCHAR(50) NOT NULL,
    description     TEXT NOT NULL,
    created_by_id   UUID NOT NULL REFERENCES team_members(id),
    created_at      TIMESTAMPTZ NOT NULL
);
CREATE INDEX ix_notes_application_id ON application_notes(application_id);


CREATE TABLE stage_history (
    id              UUID PRIMARY KEY,
    application_id  UUID NOT NULL REFERENCES applications(id) ON DELETE CASCADE,
    from_stage      VARCHAR(20) NOT NULL,
    to_stage        VARCHAR(20) NOT NULL,
    changed_by_id   UUID NOT NULL REFERENCES team_members(id),
    changed_at      TIMESTAMPTZ NOT NULL,
    reason          TEXT
);
CREATE INDEX ix_stage_history_application_id ON stage_history(application_id);

-- application_scores (one row per dimension per application)
CREATE TABLE application_scores (
    id              UUID PRIMARY KEY,
    application_id  UUID NOT NULL REFERENCES applications(id) ON DELETE CASCADE,
    dimension       VARCHAR(50) NOT NULL,     -- culture_fit | interview | assessment
    score           INT NOT NULL CHECK (score BETWEEN 1 AND 5),
    comment         TEXT,
    set_by_id       UUID NOT NULL REFERENCES team_members(id),
    set_at          TIMESTAMPTZ NOT NULL,
    UNIQUE(application_id, dimension)          -- one score per dimension
);
CREATE INDEX ix_scores_application_id ON application_scores(application_id);
```

<!-- Why these indexes? -->

- `ix_applications_job_stage` - `GET /api/jobs/{jobId}/applications?stage=screening` filters on both columns every time.
- `ix_notes_application_id`, `ix_stage_history_application_id`, `ix_scores_application_id` - `GET /api/applications/{id}` joins all three tables by `application_id`.

<!-- Query for `GET /api/applications/{id}` -->

```sql
SELECT a.*, n.*, s.*, sh.*,
       tm_n.name AS note_author,
       tm_s.name AS score_author,
       tm_sh.name AS stage_changer
FROM applications a
LEFT JOIN application_notes n   ON n.application_id = a.id
LEFT JOIN team_members tm_n     ON tm_n.id = n.created_by_id
LEFT JOIN application_scores s  ON s.application_id = a.id
LEFT JOIN team_members tm_s     ON tm_s.id = s.set_by_id
LEFT JOIN stage_history sh      ON sh.application_id = a.id
LEFT JOIN team_members tm_sh    ON tm_sh.id = sh.changed_by_id
WHERE a.id = $1;
```

**Round-trips:** 1. EF Core generates this as a single query (thanks to `.Include()` with navigation properties). In the current implementation this is exactly 1 round-trip.

---

<!-- ## 2. Scoring Design Trade-off -->

<!-- ### (a) Three separate endpoints vs. one generic endpoint -->

<!-- **Why three separate endpoints is better:** -->
i. Each endpoint has a clear, auditable contract. A recruiter setting `culture-fit` can't accidentally blank out the `interview` score in the same request.
ii. Validation is dimension-specific. If `culture-fit` ever gets a different score range or extra required fields, you don't need to add conditional logic to a shared body.
iii. HTTP semantics are cleaner: `PUT /scores/culture-fit` is idempotent and self-describing. A generic `PUT /scores` accepting `{"dimension": "culture_fit", "score": 4}` works but is less RESTful.
iv Permissions can be scoped per dimension in the future (e.g. only hiring managers can set `assessment`).

<!-- **When one generic endpoint would be better:** -->
i. If the three dimensions are truly identical and the product never plans to differentiate them, the repetition of three routes adds maintenance cost for no gain.
ii. If the client always sends all three at once (e.g. a form that submits a full scorecard), a single body avoids three sequential requests.

<!-- ### (b) Storing score history -->

<!-- Schema change: replace the `UNIQUE(application_id, dimension)` constraint with a composite index, and add `is_current BOOLEAN` or simply keep all rows and query for the latest: -->

```sql
CREATE TABLE application_scores (
    id              UUID PRIMARY KEY,
    application_id  UUID NOT NULL REFERENCES applications(id) ON DELETE CASCADE,
    dimension       VARCHAR(50) NOT NULL,
    score           INT NOT NULL CHECK (score BETWEEN 1 AND 5),
    comment         TEXT,
    set_by_id       UUID NOT NULL REFERENCES team_members(id),
    set_at          TIMESTAMPTZ NOT NULL
    -- REMOVED: UNIQUE(application_id, dimension)
);
CREATE INDEX ix_scores_application_dimension ON application_scores(application_id, dimension, set_at DESC);
```

To get the current score: `SELECT DISTINCT ON (dimension) * FROM application_scores WHERE application_id = $1 ORDER BY dimension, set_at DESC`.

**Endpoint change:** the `PUT` endpoints stay `PUT` - they now insert a new row instead of upsert. The profile endpoint (`GET /api/applications/{id}`) would return the latest score per dimension, and you could add a `GET /api/applications/{id}/scores/{dimension}/history` endpoint to expose the full history.

---

## 3. Debugging Question

A recruiter says: *"I moved a candidate to Interview yesterday but today the system says they're still in Screening."*

<!-- **Step-by-step investigation:** -->

1. **Check `stage_history` first.** `SELECT * FROM stage_history WHERE application_id = '<id>' ORDER BY changed_at DESC;` - did a `screening -> interview` row ever get written? If yes, the move happened and something overwrote it. If no, the request never committed.

2. **Check the application's current stage.** `SELECT stage FROM applications WHERE id = '<id>';` - what does the DB actually say right now?

3. **Check the API logs for that timestamp.** Search for `PATCH /api/applications/<id>/stage` around the time the recruiter made the move. Did the request arrive? What status code was returned?

4. **Check if the `X-Team-Member-Id` header was valid.** If the header was missing or invalid, the endpoint returns `400` and the stage is never updated. The recruiter may have seen a stale UI state.

5. **Check for a concurrent overwrite.** Did another team member move the candidate *back* to `screening` after the recruiter moved them to `interview`? The `stage_history` table would show two rows - one forward, one back.

6. **Check client-side caching.** If the recruiter is using a browser app, the UI might be showing a cached version of the application profile. Ask them to hard-refresh and verify what `/api/applications/{id}` returns right now.

7. **Check for a failed transaction.** If the DB was under load or the API process restarted mid-request, `SaveChangesAsync` could have thrown after the controller logic but before the commit. Look for error logs around that timestamp.

8. **Reproduce it.** Try to `PATCH /stage` on a test application and observe whether the `stage_history` row appears within the same transaction.

---

<!-- ## 4. Honest Self-Assessment -->

| Skill | Rating (1-5) | Note |
|-------|-------------|------|
| **C#** | 2 | Comfortable with the language basics and ASP.NET Core patterns; still building depth in advanced async and memory management. |
| **SQL** | 4 | Solid on queries, joins, and indexes; less experienced with complex window functions and query plan optimization. |
| **Git** | 4 | Daily use of branching, rebasing, and pull requests; haven't led a large multi-team workflow yet. |
| **REST API design** | 3 | Understand resource modeling, HTTP semantics, and versioning principles; this project helped me apply them deliberately. |
| **Writing tests** | 2 | Can write unit and basic integration tests; still developing confidence with test doubles, factories, and broader coverage strategies. |
