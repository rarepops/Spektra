#!/usr/bin/env node

// Has npm-smoke.yml test a release on every platform, waits for it, and says
// what that means for the release. The last job of release.yml runs this.
//
//     node packaging/npm/start-smoke.mjs --version 0.24.1
//
// The tests are a run of their own because GitHub cancels a job it finds no
// machine for, one cancelled job turns its whole run red, and only a run that
// has ended can try a job again. So the release starts them, judges them by
// their jobs, and has a job that never got a machine tried again.
//
// If there is still no machine after the last try, the release ends green with
// a warning: nothing is known to be wrong. Everything else that is not a
// success ends it red, and what is in doubt counts as failed, because a failed
// test taken for a missing machine is a broken release called good.
//
// Flags:
//   --version X.Y.Z  the version to test
//   --build RUN_ID   test the archives this release run built, instead of the
//                    version that is on npm
//   --poll SECONDS   how long to wait between two looks at the run (default 20)
//
// Environment: GITHUB_REPOSITORY, GITHUB_REF_NAME, GITHUB_API_URL and, for a
// summary, GITHUB_STEP_SUMMARY, all of which GitHub sets; and GH_TOKEN, which
// needs to write actions and read checks.

import { appendFileSync } from 'node:fs';
import process from 'node:process';

const opts = { poll: 20 };
const argv = process.argv.slice(2);
for (let i = 0; i < argv.length; i++) {
    if (['--version', '--build', '--poll'].includes(argv[i])) opts[argv[i].slice(2)] = argv[++i];
    else die(`unknown argument ${argv[i]}`);
}

function die(message) {
    console.error(`\nstart-smoke: ${message}`);
    process.exit(1);
}

if (!opts.version) die('--version is required');

const { GH_TOKEN, GITHUB_API_URL, GITHUB_REF_NAME, GITHUB_REPOSITORY, GITHUB_STEP_SUMMARY } = process.env;
for (const name of ['GH_TOKEN', 'GITHUB_API_URL', 'GITHUB_REF_NAME', 'GITHUB_REPOSITORY'])
    if (!process.env[name]) die(`${name} is not set`);

const pause = () => new Promise((resolve) => setTimeout(resolve, opts.poll * 1000));
const SENDS = 5;

/// One request to GitHub's API. A 5xx, a 429 and a dropped connection are not
/// answers, so the request is sent again: this can take an hour, and a blip in
/// it says nothing about the release. Any other error is an answer, and ends
/// the script.
async function github(method, route, body) {
    let problem;
    for (let sent = 0; sent < SENDS; sent++) {
        if (sent > 0) await pause();
        try {
            const response = await fetch(`${GITHUB_API_URL}/repos/${GITHUB_REPOSITORY}/${route}`, {
                method,
                headers: {
                    accept: 'application/vnd.github+json',
                    authorization: `Bearer ${GH_TOKEN}`,
                    'x-github-api-version': '2026-03-10',
                },
                body: body && JSON.stringify(body),
            });
            const text = await response.text();
            if (response.ok) return text && JSON.parse(text);
            problem = response.status;
            if (problem !== 429 && problem < 500) die(`${method} ${route} was refused with ${problem}: ${text}`);
        } catch (e) {
            // Never the error's own message: it can quote a header, and with it
            // the token. The cause is about the connection.
            problem = e.cause?.code ?? e.cause?.message ?? e.name;
        }
    }
    die(`${method} ${route} failed ${SENDS} times in a row, the last time with ${problem}`);
}

// --- start the run ---

const { workflow_run_id: id, html_url: url } = await github('POST', 'actions/workflows/npm-smoke.yml/dispatches', {
    ref: GITHUB_REF_NAME,
    // JSON leaves out a build that is undefined. An empty one must not be sent
    // in its place.
    inputs: { version: opts.version, build: opts.build },
});
console.log(`start-smoke: testing ${opts.version} in ${url}`);

// --- wait for it, and try again what got no machine ---

// GitHub looks for a machine for 15 minutes each time, so this is an hour.
const TRIES = 4;
const NO_MACHINE = 'cancelled, GitHub had no machine for it';

/// Waits for `attempt` to end and returns its number and its jobs, or those of
/// a later one if somebody has started the run again by hand. The pause comes
/// first, since nothing is over right after a start.
async function ended(attempt) {
    for (;;) {
        await pause();
        const run = await github('GET', `actions/runs/${id}`);
        // The status alone is not enough: right after a rerun GitHub can still
        // answer with the attempt before it, which is completed.
        if (run.status !== 'completed' || run.run_attempt < attempt) continue;
        // Nor is the run alone: its list of jobs could lag behind it, and a job
        // without a result would count as failed.
        const { jobs } = await github('GET', `actions/runs/${id}/attempts/${run.run_attempt}/jobs`);
        if (jobs.every((job) => job.status === 'completed')) return { attempt: run.run_attempt, jobs };
    }
}

/// What became of one platform: GitHub's own word, or NO_MACHINE. A job that
/// was cancelled while it waited for a machine looks the same whether there was
/// none or somebody cancelled it. Only the annotation says which.
async function resultOf(job) {
    if (job.conclusion !== 'cancelled' || job.steps?.length !== 0) return job.conclusion;
    const annotations = await github('GET', `check-runs/${job.id}/annotations`);
    return annotations.some((a) => a.message?.includes('not acquired by Runner')) ? NO_MACHINE : job.conclusion;
}

let attempt = 0;
let jobs;
let results;
let bad;
let noMachine;
for (;;) {
    ({ attempt, jobs } = await ended(attempt + 1));
    results = await Promise.all(jobs.map(async (job) => ({ name: job.name, result: await resultOf(job) })));
    for (const { name, result } of results) console.log(`  ${name}: ${result}`);

    bad = results.filter(({ result }) => result !== 'success');
    noMachine = bad.length > 0 && bad.every(({ result }) => result === NO_MACHINE);
    if (!noMachine || attempt >= TRIES) break;
    console.log(`start-smoke: trying again, ${attempt + 1} of ${TRIES}`);
    await github('POST', `actions/runs/${id}/rerun-failed-jobs`);
}

// --- say what it means ---

if (GITHUB_STEP_SUMMARY)
    appendFileSync(GITHUB_STEP_SUMMARY, `[Tests of ${opts.version}](${url})\n\n`
        + results.map(({ name, result }) => `- ${name}: ${result}\n`).join(''));

// Joined without a comma, which would end the title of a warning. The message
// repeats the title because `gh run view` shows the message alone.
const names = bad.map(({ name }) => name).join(' and ');
if (results.length > 0 && bad.length === 0) {
    console.log('start-smoke: passed');
} else if (noMachine) {
    console.log(`::warning title=Not tested on ${names}::Not tested on ${names}: GitHub had no free machine in ${attempt} tries. `
        + `Nothing is known to be wrong. To try again later: gh run rerun ${id} --failed`);
} else {
    console.log(`::error title=Smoke test failed::${names ? `${names} did not pass` : 'The run has no jobs'}, see ${url}`);
    process.exit(1);
}
