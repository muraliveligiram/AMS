/**
 * The access token lives only in memory (never localStorage), so an XSS payload cannot lift a
 * long-lived credential from storage. The refresh token is an httpOnly cookie the browser sends to
 * /api/auth/* automatically; a page reload restores the session by calling /auth/refresh.
 */
let accessToken: string | null = null;

export const tokenStore = {
  get: () => accessToken,
  set: (token: string | null) => {
    accessToken = token;
  },
};
