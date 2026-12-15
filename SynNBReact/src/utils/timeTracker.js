
/**
 * SynNB - Time Tracking Utility
 *
 * Measures:
 * 1. Total test completion time
 * 2. Individual question response time
 *
 * Unit: Milliseconds (ms)
 */

let testStartTime = null;
let testEndTime = null;
let questionStartTime = null;

let currentQuestionId = null;
let questionResults = [];

/**
 * Starts a new test session.
 */
export function startTest() {
    testStartTime = performance.now();
    testEndTime = null;
    questionStartTime = null;
    currentQuestionId = null;
    questionResults = [];

    return {
        started: true,
        timestamp: testStartTime
    };
}

/**
 * Starts timing an individual question.
 *
 * @param {string|number} questionId
 */
export function startQuestion(questionId) {
    if (testStartTime === null) {
        throw new Error("Test has not started.");
    }

    if (testEndTime !== null) {
        throw new Error("Test has already ended.");
    }

    if (questionStartTime !== null) {
        throw new Error("Previous question has not ended.");
    }

    questionStartTime = performance.now();
    currentQuestionId = questionId;

    return {
        questionId,
        started: true,
        timestamp: questionStartTime
    };
}

/**
 * Ends the current question and calculates response time.
 *
 * @param {string|number} questionId
 */
export function endQuestion(questionId) {
    if (testStartTime === null) {
        throw new Error("Test has not started.");
    }

    if (questionStartTime === null) {
        throw new Error("Question timer has not started.");
    }

    if (questionId !== currentQuestionId) {
        throw new Error("Question ID does not match.");
    }

    const answeredAt = performance.now();

    const responseTimeMs = Math.round(
        answeredAt - questionStartTime
    );

    const result = {
        questionId: currentQuestionId,
        responseTimeMs,
        responseTimeSeconds: Number(
            (responseTimeMs / 1000).toFixed(3)
        )
    };

    questionResults.push(result);

    questionStartTime = null;
    currentQuestionId = null;

    return result;
}

/**
 * Ends the test and calculates total duration.
 */
export function endTest() {
    if (testStartTime === null) {
        throw new Error("Test has not started.");
    }

    if (testEndTime !== null) {
        throw new Error("Test has already ended.");
    }

    if (questionStartTime !== null) {
        throw new Error(
            "Current question must be completed before ending the test."
        );
    }

    testEndTime = performance.now();

    const totalDurationMs = Math.round(
        testEndTime - testStartTime
    );

    const totalResponseTimeMs = questionResults.reduce(
        (total, question) => total + question.responseTimeMs,
        0
    );

    return {
        totalDurationMs,

        totalDurationSeconds: Number(
            (totalDurationMs / 1000).toFixed(3)
        ),

        totalResponseTimeMs,

        totalResponseTimeSeconds: Number(
            (totalResponseTimeMs / 1000).toFixed(3)
        ),

        totalQuestions: questionResults.length,

        averageResponseTimeMs:
            questionResults.length > 0
                ? Math.round(
                    totalResponseTimeMs / questionResults.length
                )
                : 0,

        questions: [...questionResults]
    };
}

/**
 * Returns current test information without ending the test.
 */
export function getTestProgress() {
    if (testStartTime === null) {
        return null;
    }

    const currentTime = performance.now();

    return {
        elapsedTimeMs: Math.round(
            currentTime - testStartTime
        ),

        answeredQuestions: questionResults.length,

        totalResponseTimeMs: questionResults.reduce(
            (total, question) => total + question.responseTimeMs,
            0
        ),

        questions: [...questionResults]
    };
}

/**
 * Resets all tracking data.
 */
export function resetTest() {
    testStartTime = null;
    testEndTime = null;
    questionStartTime = null;
    currentQuestionId = null;
    questionResults = [];

    return {
        reset: true
    };
}

/**
 * Returns all completed question results.
 */
export function getQuestionResults() {
    return [...questionResults];
}
