import { go, settle, sleep, glide, moveTo, clickOn, tryClick, smoothScroll } from './lib.mjs';

// Each scene: { persona?, secs, prep?, run }. prep loads the page without recording; run is what the viewer sees.
// Nothing here changes data: every scene only looks, so the site never needs re-seeding after a take.
// Dates in the seed are relative to the day it ran, so re-seed (docker compose run --rm --no-deps seed) before a capture session.
export const scenes = {
  // s1 and s16 are title cards drawn by Remotion.

  s2: { // clinician: the week grid
    persona: 'clinician', secs: 9,
    prep: async ({ page }) => { await go(page, '/week'); },
    run: async ({ page }) => {
      await glide(page, 620, 300); await sleep(900);
      await glide(page, 980, 420, 30); await sleep(1100);
      await smoothScroll(page, 300); await sleep(1500);
      await glide(page, 700, 520, 24); await sleep(900);
    },
  },

  s3: { // clinician: earnings
    persona: 'clinician', secs: 8,
    prep: async ({ page }) => { await go(page, '/earnings'); },
    run: async ({ page }) => {
      await glide(page, 520, 260); await sleep(900);
      await glide(page, 1000, 260, 30); await sleep(1100);
      await smoothScroll(page, 360); await sleep(1500);
    },
  },

  s4: { // signed out: the home page with the approval email and text
    secs: 9,
    prep: async ({ page }) => { await go(page, '/'); },
    run: async ({ page }) => {
      await glide(page, 1050, 330); await sleep(1800);
      await glide(page, 1100, 520, 30); await sleep(1600);
      await smoothScroll(page, 700, 40); await sleep(1500);
    },
  },

  s5: { // facility approver: the approval email in the inbox
    persona: 'approver', secs: 9,
    prep: async ({ page }) => { await go(page, '/messages?open=approval'); },
    run: async ({ page }) => {
      await glide(page, 400, 300); await sleep(1400);
      await glide(page, 1000, 420, 30); await sleep(1800);
      await smoothScroll(page, 300); await sleep(1500);
    },
  },

  s6: { // facility approver: the queue (looks, never approves)
    persona: 'approver', secs: 8,
    prep: async ({ page }) => { await go(page, '/approvals'); },
    run: async ({ page }) => {
      await glide(page, 600, 300); await sleep(900);
      const boxes = page.getByRole('checkbox');
      for (let i = 0; i < Math.min(3, await boxes.count()); i++) await clickOn(page, boxes.nth(i), { wait: 500 });
      await sleep(1200);
      await glide(page, 520, 600, 24); await sleep(1200);
    },
  },

  s7: { // admin: every timesheet by status
    persona: 'admin', secs: 8,
    prep: async ({ page }) => { await go(page, '/timesheets'); },
    run: async ({ page }) => {
      await glide(page, 500, 330); await sleep(1100);
      await glide(page, 1000, 380, 34); await sleep(1300);
      await smoothScroll(page, 300); await sleep(1500);
    },
  },

  s8: { // admin: a timesheet with its calculated pay lines
    persona: 'admin', secs: 10,
    prep: async ({ page }) => { await go(page, '/timesheets'); },
    run: async ({ page }) => {
      await glide(page, 700, 340); await sleep(500);
      await clickOn(page, page.locator('a[href*="/timesheets/"]').first(), { wait: 1800 });
      await smoothScroll(page, 420); await sleep(1700);
      await smoothScroll(page, 420); await sleep(1700);
    },
  },

  s9: { // billing: invoices
    persona: 'billing', secs: 8,
    prep: async ({ page }) => { await go(page, '/invoices'); },
    run: async ({ page }) => {
      await glide(page, 500, 260); await sleep(1100);
      await glide(page, 980, 300, 30); await sleep(1300);
      await smoothScroll(page, 300); await sleep(1500);
    },
  },

  s10: { // billing: an issued invoice and where a line came from
    persona: 'billing', secs: 9,
    prep: async ({ page }) => { await go(page, '/invoices'); },
    run: async ({ page }) => {
      await glide(page, 700, 340); await sleep(500);
      await clickOn(page, page.locator('a[href*="/invoices/"]').first(), { wait: 1800 });
      await smoothScroll(page, 380); await sleep(1500);
      await tryClick(page, page.getByRole('button', { name: /Where did/ }), { wait: 1700 });
      await sleep(1200);
    },
  },

  s11: { // payroll: batches
    persona: 'payroll', secs: 8,
    prep: async ({ page }) => { await go(page, '/payroll'); },
    run: async ({ page }) => {
      await glide(page, 520, 300); await sleep(1100);
      await glide(page, 960, 340, 30); await sleep(1300);
      await smoothScroll(page, 260); await sleep(1500);
    },
  },

  s12: { // admin: overview
    persona: 'admin', secs: 10,
    prep: async ({ page }) => { await go(page, '/'); },
    run: async ({ page }) => {
      await glide(page, 520, 260); await sleep(1100);
      await glide(page, 1000, 280, 30); await sleep(1200);
      await smoothScroll(page, 520, 40); await sleep(1600);
      await smoothScroll(page, 520, 40); await sleep(1600);
    },
  },

  s13: { // facility approver: the facility home
    persona: 'approver', secs: 8,
    prep: async ({ page }) => { await go(page, '/facility'); },
    run: async ({ page }) => {
      await glide(page, 520, 260); await sleep(1100);
      await smoothScroll(page, 420); await sleep(1500);
      await smoothScroll(page, 420); await sleep(1500);
    },
  },

  s14: { // admin: the audit trail
    persona: 'admin', secs: 8,
    prep: async ({ page }) => { await go(page, '/audit'); },
    run: async ({ page }) => {
      await glide(page, 560, 330); await sleep(1200);
      await smoothScroll(page, 320); await sleep(1600);
      await glide(page, 900, 480, 24); await sleep(1200);
    },
  },

  s15: { // signed out: the published pay rules
    secs: 8,
    prep: async ({ page }) => { await go(page, '/pay-rules'); },
    run: async ({ page }) => {
      await glide(page, 600, 320); await sleep(1000);
      await smoothScroll(page, 520, 40); await sleep(1600);
      await smoothScroll(page, 520, 40); await sleep(1600);
    },
  },
};
