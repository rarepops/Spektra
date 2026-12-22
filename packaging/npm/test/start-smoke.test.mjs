// What start-smoke.mjs makes of a test run, found out by running it against a
// GitHub that plays back recorded answers. It can be wrong in two directions,
// and one is worse: a machine GitHub did not have turning a release red is a
// nuisance, but a failed test taken for a missing machine is a broken release
// called good. Run with:
//
//     node --test packaging/npm/test/start-smoke.test.mjs

import test from 'node:test';
import assert from 'node:assert/strict';
import { execFile } from 'node:child_process';
import { once } from 'node:events';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { createServer } from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const SCRIPT = fileURLToPath(new URL('../start-smoke.mjs', import.meta.url));
const TOKEN = 'the-token-nobody-may-see';
const RUN = 4711;
const RUN_URL = `https://github.com/octo-org/octo-repo/actions/runs/${RUN}`;

// --- jobs, as GitHub records them ---

let nextId = 88001;
const STEPS = [{ name: 'Set up job', status: 'completed', conclusion: 'success', number: 1 }];
const note = (annotation_level, message) => ({ annotation_level, message, title: '' });

const ran = (name, conclusion, ...annotations) => ({
    id: nextId++, name, status: 'completed', conclusion,
    runner_id: 21, runner_name: 'GitHub Actions 21', steps: STEPS, annotations,
});
const passed = (name) => ran(name, 'success');
const failed = (name) => ran(name, 'failure', note('failure', 'Process completed with exit code 1.'));

const neverStarted = (name, ...annotations) => ({
    id: nextId++, name, status: 'completed', conclusion: 'cancelled',
    runner_id: 0, runner_name: '', steps: [], annotations,
});
// What 0.27.3 got for its Apple silicon Mac.
const noMachine = (name) => neverStarted(name,
    note('failure', 'The job was not acquired by Runner of type hosted even after multiple attempts'),
    note('notice', 'Due to capacity constraints, jobs targeting macOS arm64 runners may experience longer queue times.'));
// The same in everything but the annotation, and no reason to try again.
const superseded = (name) => neverStarted(name,
    note('failure', 'Canceling since a higher priority waiting request for npm-smoke exists'));

const [WINDOWS, LINUX, INTEL, ARM] = ['Windows x64', 'Linux x64 (glibc)', 'macOS x64', 'macOS arm64'];

/// The jobs of one attempt: every platform passed, except for those given.
const jobs = (...others) => [WINDOWS, LINUX, INTEL, ARM]
    .map((name) => others.find((job) => job.name === name) ?? passed(name));

// --- a GitHub to run it against ---

/// What asking for the run answers during attempt `n`, one look at a time. The
/// last answer stays. Nothing is over on the first look, and until it is no job
/// is listed, so a script that does not wait is caught.
const looks = (n) => [
    { status: 'queued', run_attempt: n },
    { status: 'in_progress', run_attempt: n },
    { status: 'completed', run_attempt: n },
];

/// Runs the script against a GitHub with one test run in it, which plays back
/// `attempts`: a list of jobs for each time it is started. The first time they
/// are listed, the job named `late` still seems to run.
async function startSmoke(t, attempts, { args = [], env = {}, look = looks, late } = {}) {
    const requests = [];
    let current = 1;
    let ahead = look(current);
    const isRunning = () => ahead.length > 1;

    function answer(request, headers) {
        if (headers.authorization !== `Bearer ${TOKEN}`) return [401, { message: 'Bad credentials' }];

        if (request === 'POST actions/workflows/npm-smoke.yml/dispatches') {
            // Older versions of the API do not say which run was started.
            if (headers['x-github-api-version'] !== '2026-03-10') return [204, ''];
            return [200, { workflow_run_id: RUN, html_url: RUN_URL }];
        }
        if (request === `GET actions/runs/${RUN}`) {
            const seen = isRunning() ? ahead.shift() : ahead[0];
            return seen === 502 ? [502, '<html>Bad gateway</html>'] : [200, { id: RUN, html_url: RUN_URL, ...seen }];
        }
        if (request === `POST actions/runs/${RUN}/rerun-failed-jobs`) {
            if (isRunning()) return [403, { message: 'This workflow is already running' }];
            if (current === attempts.length) return [403, { message: 'This workflow run cannot be retried' }];
            ahead = look(++current);
            return [201, {}];
        }
        for (let n = 1; n <= current; n++) {
            if (request !== `GET actions/runs/${RUN}/attempts/${n}/jobs`) continue;
            // In its first seconds a real run can have no jobs listed either.
            if (n === current && isRunning()) return [200, { total_count: 0, jobs: [] }];
            const listed = attempts[n - 1].map(({ annotations, ...job }) =>
                job.name === late ? { ...job, status: 'in_progress', conclusion: null } : job);
            late = undefined;
            return [200, { total_count: listed.length, jobs: listed }];
        }
        const job = attempts.flat().find(({ id }) => request === `GET check-runs/${id}/annotations`);
        return job ? [200, job.annotations] : [404, { message: 'Not Found' }];
    }

    const server = createServer(async (incoming, response) => {
        let body = '';
        for await (const chunk of incoming) body += chunk;
        const request = `${incoming.method} ${incoming.url.replace('/repos/octo-org/octo-repo/', '')}`;
        requests.push({ request, body: body && JSON.parse(body) });
        const [status, content] = answer(request, incoming.headers);
        response.writeHead(status).end(typeof content === 'string' ? content : JSON.stringify(content));
    });
    t.after(() => server.close());
    // Not any free port will do: `fetch` refuses a list of them, as browsers do,
    // and the highest is 10080. Windows hands those out too once Visual Studio
    // has widened its dynamic range.
    do {
        server.close();
        server.listen(0, '127.0.0.1');
        await once(server, 'listening');
    } while (server.address().port <= 10080);

    const { code, output } = await new Promise((resolve) => {
        execFile(process.execPath, [SCRIPT, '--version', '1.2.3', '--poll', '0', ...args], {
            timeout: 30_000,
            // Nothing is inherited: on a CI runner that would include the real
            // GITHUB_STEP_SUMMARY, and these made-up results would land in it.
            env: {
                GH_TOKEN: TOKEN,
                GITHUB_API_URL: `http://127.0.0.1:${server.address().port}`,
                GITHUB_REF_NAME: 'v1.2.3',
                GITHUB_REPOSITORY: 'octo-org/octo-repo',
                ...env,
            },
        }, (error, stdout, stderr) => resolve({ code: error ? error.code : 0, output: stdout + stderr }));
    });
    assert.ok(!output.includes(TOKEN), 'the token was printed');
    const reruns = requests.filter(({ request }) => request.endsWith('/rerun-failed-jobs')).length;
    return { code, output, requests, reruns };
}

function assertPassed({ code, output }) {
    assert.equal(code, 0, output);
    assert.doesNotMatch(output, /::(warning|error)/);
}

/// Red, with the way to the run that says why, and not started again for it.
function assertFailed({ code, output, reruns }, expectedReruns = 0) {
    assert.equal(code, 1, output);
    assert.equal(reruns, expectedReruns, output);
    assert.match(output, new RegExp(`^::error\\b.*${RUN_URL}`, 'm'));
    assert.doesNotMatch(output, /::warning/);
}

/// The one warning, taken apart as GitHub's runner does it, for which a comma
/// ends the title. Both halves count: the web page shows the title in bold,
/// `gh run view` shows the message alone.
function warningIn(output) {
    const [, title, message] = output.match(/^::warning title=([^,:]*)[^:]*::(.*)$/m) ?? [];
    return { title, message };
}

// --- what comes of it ---

test('every platform passing is a pass, and the tag and version are what was tested', async (t) => {
    const result = await startSmoke(t, [jobs()]);
    assertPassed(result);
    assert.equal(result.reruns, 0);
    assert.ok(result.output.includes(RUN_URL), result.output);
    // No `build` key at all: npm-smoke.yml installs from npm only without one.
    assert.deepEqual(result.requests[0], {
        request: 'POST actions/workflows/npm-smoke.yml/dispatches',
        body: { ref: 'v1.2.3', inputs: { version: '1.2.3' } },
    });
});

test('the build to test is passed on', async (t) => {
    const result = await startSmoke(t, [jobs()], { args: ['--build', '123'] });
    assertPassed(result);
    assert.deepEqual(result.requests[0].body.inputs, { version: '1.2.3', build: '123' });
});

test('a platform that gets its machine on the second try is a pass', async (t) => {
    const result = await startSmoke(t, [jobs(noMachine(ARM)), jobs()]);
    assertPassed(result);
    assert.equal(result.reruns, 1);
});

test('a platform that never gets a machine is a warning after four tries', async (t) => {
    const never = () => jobs(noMachine(ARM));
    const { code, output, reruns } = await startSmoke(t, [never(), never(), never(), never()]);
    assert.equal(code, 0, output);
    assert.equal(reruns, 3);
    const { title, message } = warningIn(output);
    assert.equal(title, `Not tested on ${ARM}`);
    assert.ok(message.includes(`Not tested on ${ARM}`), message);
    assert.ok(message.includes(`gh run rerun ${RUN} --failed`), message);
    assert.doesNotMatch(output, /::error/);
});

test('every platform without a machine is named', async (t) => {
    const never = () => jobs(noMachine(INTEL), noMachine(ARM));
    const { code, output } = await startSmoke(t, [never(), never(), never(), never()]);
    assert.equal(code, 0, output);
    const { title, message } = warningIn(output);
    for (const text of [title, message])
        for (const name of [INTEL, ARM]) assert.ok(text.includes(name), output);
});

test('a failed test is a failure', async (t) => {
    assertFailed(await startSmoke(t, [jobs(failed(LINUX)), jobs()]));
});

test('a missing machine does not excuse a test that failed next to it', async (t) => {
    assertFailed(await startSmoke(t, [jobs(failed(LINUX), noMachine(ARM)), jobs()]));
});

test('a test that fails once its machine is there is a failure', async (t) => {
    assertFailed(await startSmoke(t, [jobs(noMachine(ARM)), jobs(failed(ARM)), jobs()]), 1);
});

test('a job cancelled for another reason is not a missing machine', async (t) => {
    assertFailed(await startSmoke(t, [jobs(superseded(ARM)), jobs()]));
});

test('a job that failed or had started is not a missing machine, whatever its annotations say', async (t) => {
    assertFailed(await startSmoke(t, [jobs({ ...noMachine(ARM), conclusion: 'failure' }), jobs()]));
    assertFailed(await startSmoke(t, [jobs({ ...noMachine(ARM), steps: STEPS }), jobs()]));
});

test('a run without a single job is a failure', async (t) => {
    assertFailed(await startSmoke(t, [[], jobs()]));
});

test('the attempt before a rerun is not judged a second time', async (t) => {
    // Right after a rerun GitHub can still answer with the old attempt, which
    // is completed.
    const look = (n) => n === 1 ? looks(n) : [{ status: 'completed', run_attempt: n - 1 }, ...looks(n)];
    const result = await startSmoke(t, [jobs(noMachine(ARM)), jobs()], { look });
    assertPassed(result);
    assert.equal(result.reruns, 1);
});

test('a job list that lags behind its run is looked at again', async (t) => {
    const result = await startSmoke(t, [jobs()], { late: ARM });
    assertPassed(result);
    assert.equal(result.reruns, 0);
});

test('a bad gateway while waiting is asked again', async (t) => {
    assertPassed(await startSmoke(t, [jobs()], { look: (n) => [502, ...looks(n)] }));
});

test('a request GitHub refuses ends it, saying which one and why', async (t) => {
    // The GitHub above knows one repository, and this is another.
    const { code, output, requests } = await startSmoke(t, [jobs()], { env: { GITHUB_REPOSITORY: 'octo-org/elsewhere' } });
    assert.equal(code, 1, output);
    assert.equal(requests.length, 1);
    assert.match(output, /POST .*npm-smoke\.yml\/dispatches.* 404.*Not Found/);
});

test('a request GitHub never answers ends it too', async (t) => {
    const { code, output } = await startSmoke(t, [jobs()], { look: () => [502] });
    assert.equal(code, 1, output);
    assert.match(output, /GET .*actions\/runs\/4711.* 502/);
});

test('a variable GitHub did not set is named before anything is started', async (t) => {
    const { code, output, requests } = await startSmoke(t, [jobs()], { env: { GITHUB_REF_NAME: '' } });
    assert.equal(code, 1, output);
    assert.equal(requests.length, 0);
    assert.match(output, /GITHUB_REF_NAME/);
});

test('the job summary links the run and gives each platform its result', async (t) => {
    const dir = mkdtempSync(path.join(os.tmpdir(), 'spektra-start-smoke-'));
    t.after(() => rmSync(dir, { recursive: true, force: true }));
    const file = path.join(dir, 'summary.md');
    await startSmoke(t, [jobs(failed(LINUX), noMachine(ARM))], { env: { GITHUB_STEP_SUMMARY: file } });
    const summary = readFileSync(file, 'utf8');
    assert.ok(summary.includes(RUN_URL), summary);
    assert.match(summary, /Windows x64.*success/);
    assert.match(summary, /Linux x64 \(glibc\).*failure/);
    assert.match(summary, /macOS x64.*success/);
    assert.match(summary, /macOS arm64.*no machine/);
});
