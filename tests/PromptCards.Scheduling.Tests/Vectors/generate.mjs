import { writeFileSync } from "node:fs";
import { createEmptyCard, fsrs, FSRSVersion } from "ts-fsrs";

const DAY_MS = 24 * 60 * 60 * 1000;
const START = Date.UTC(2026, 0, 1);
const [AGAIN, HARD, GOOD, EASY] = [1, 2, 3, 4];

function mulberry32(seed) {
  return () => {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function replay(name, answerAt, { desiredRetention = 0.9, maximumInterval = 36500 } = {}) {
  const scheduler = fsrs({
    request_retention: desiredRetention,
    maximum_interval: maximumInterval,
    enable_fuzz: false,
    enable_short_term: true,
    learning_steps: [],
    relearning_steps: [],
  });
  const answers = [];
  let now = START;
  let card = createEmptyCard(new Date(now));

  for (let i = 0; ; i++) {
    const answer = answerAt(i, card.scheduled_days);
    if (!answer) {
      return { name, desiredRetention, maximumInterval, answers };
    }
    const [elapsedDays, rating] = answer;
    now += elapsedDays * DAY_MS;
    card = scheduler.next(card, new Date(now), rating).card;
    answers.push({
      elapsedDays,
      rating,
      stability: card.stability,
      difficulty: card.difficulty,
      interval: card.scheduled_days,
    });
  }
}

const fixed = (name, answers, options) => replay(name, (i) => answers[i], options);

const onTime = (name, ratings, options) =>
  replay(name, (i, interval) => (i < ratings.length ? [i === 0 ? 0 : interval, ratings[i]] : undefined), options);

const repeat = (count, value) => Array(count).fill(value);

function random(index) {
  const next = mulberry32(index);
  const desiredRetention = [0.7, 0.8, 0.9, 0.95, 0.97][index % 5];
  const maximumInterval = [36500, 36500, 365, 30][index % 4];
  return replay(
    `random ${index}`,
    (i, interval) => {
      if (i === 12) {
        return undefined;
      }
      const r = next();
      const rating = r < 0.2 ? AGAIN : r < 0.35 ? HARD : r < 0.85 ? GOOD : EASY;
      const timing = next();
      if (i === 0 || timing < 0.2) {
        return [0, rating];
      }
      if (timing < 0.85) {
        return [Math.max(1, Math.round(interval * (0.5 + next()))), rating];
      }
      return [interval * 5 + 200, rating];
    },
    { desiredRetention, maximumInterval },
  );
}

const sequences = [
  onTime("first Again, then Good on time", [AGAIN, ...repeat(6, GOOD)]),
  onTime("first Hard, then Good on time", [HARD, ...repeat(6, GOOD)]),
  onTime("first Good, then Good on time", [GOOD, ...repeat(6, GOOD)]),
  onTime("first Easy, then Good on time", [EASY, ...repeat(6, GOOD)]),
  onTime("always Hard on time", repeat(10, HARD)),
  onTime("always Easy on time", repeat(8, EASY)),
  onTime("repeated lapses", [GOOD, GOOD, AGAIN, GOOD, AGAIN, AGAIN, GOOD, GOOD, AGAIN, EASY]),
  onTime("lapse at high stability", [EASY, EASY, EASY, EASY, AGAIN, GOOD, GOOD]),
  fixed("same-day Again", [[0, GOOD], [0, AGAIN], [2, GOOD]]),
  fixed("same-day Hard", [[0, GOOD], [0, HARD], [2, GOOD]]),
  fixed("same-day Good", [[0, GOOD], [0, GOOD], [2, GOOD]]),
  fixed("same-day Easy", [[0, GOOD], [0, EASY], [2, GOOD]]),
  fixed("same-day answers at high stability", [[0, EASY], [30, EASY], [0, HARD], [0, GOOD], [0, EASY], [0, AGAIN]]),
  fixed("lapse cap for a weak, long-overdue prompt", [[0, AGAIN], [212, AGAIN], [212, AGAIN], [1, GOOD]]),
  fixed("lapse cap after years", [[0, AGAIN], [3650, AGAIN], [1, HARD]]),
  fixed("long overdue Hard", [[0, GOOD], [3650, HARD], [3650, HARD]]),
  fixed("long overdue Good", [[0, GOOD], [3650, GOOD], [3650, GOOD]]),
  fixed("long overdue Easy", [[0, GOOD], [3650, EASY], [3650, EASY]]),
  fixed("answered early", [[0, EASY], [1, GOOD], [1, HARD], [1, EASY], [1, AGAIN]]),
  fixed("minimum stability", [...repeat(12, [0, AGAIN]), [1, GOOD], [1, GOOD]]),
  fixed("maximum stability", [[0, EASY], ...repeat(6, [36500, EASY]), [36500, GOOD], [36500, HARD], [36500, AGAIN]]),
  onTime("retention 0.70", [GOOD, GOOD, HARD, GOOD, EASY, AGAIN, GOOD], { desiredRetention: 0.7 }),
  onTime("retention 0.97", [GOOD, GOOD, HARD, GOOD, EASY, AGAIN, GOOD], { desiredRetention: 0.97 }),
  onTime("maximum interval 10", [GOOD, GOOD, GOOD, EASY, HARD, GOOD, EASY], { maximumInterval: 10 }),
  onTime("maximum interval 1", [GOOD, GOOD, EASY, HARD, AGAIN], { maximumInterval: 1 }),
  ...Array.from({ length: 40 }, (_, i) => random(i + 1)),
];

writeFileSync(
  new URL("fsrs6.json", import.meta.url),
  `${JSON.stringify({ generator: `ts-fsrs ${FSRSVersion}`, sequences }, null, 2)}\n`,
);
