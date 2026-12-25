import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import axios from "axios";
import App from "./App";

const prediction = {
  id: "11111111-1111-1111-1111-111111111111",
  userId: "user-1",
  name: "It will rain",
  probability: 0.7,
  revisitOn: "2025-06-01T00:00:00Z",
  isTrue: null,
  description: "",
  createdOn: "2025-01-01T00:00:00Z",
  lastUpdated: "2025-01-01T00:00:00Z",
  canShare: true,
  sharedPredictions: [],
};

const idToken = `header.${btoa(
  JSON.stringify({ sub: "user-1", email: "user@example.com" })
)}.signature`;

let post: jest.SpyInstance;

beforeEach(() => {
  window.scrollTo = jest.fn();
  post = jest
    .spyOn(axios, "post")
    .mockImplementation(async (url, body) => ({
      data: url.endsWith("/refresh") ? idToken : body,
    }));
  jest.spyOn(axios, "get").mockImplementation(async (url) => ({
    data: url.endsWith("/by-user") ? [prediction] : prediction,
  }));
});

afterEach(() => {
  jest.restoreAllMocks();
});

test("shows the prediction tabs after logging in", async () => {
  window.history.pushState({}, "", "/");
  render(<App />);

  expect(await screen.findByRole("tab", { name: "Upcoming" })).toBeVisible();
  expect(screen.getByRole("tab", { name: "Resolved" })).toBeVisible();
});

test("opens a prediction from its link, and marks it as true", async () => {
  window.history.pushState({}, "", `/p/${prediction.id}`);
  render(<App />);

  expect(await screen.findByDisplayValue(prediction.name)).toBeVisible();
  fireEvent.click(screen.getByLabelText("Looking back, was this true?"));
  fireEvent.click(screen.getByRole("button", { name: "Update" }));

  await waitFor(() =>
    expect(post).toHaveBeenCalledWith(
      "/api/prediction/update",
      expect.objectContaining({ id: prediction.id, isTrue: true })
    )
  );
  await waitFor(() =>
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument()
  );
});
