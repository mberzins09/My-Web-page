// Project-wide usings for every feature folder's Models and Services.
// They apply to both .cs and .razor files, so pages don't need their own
// @using lines for these namespaces.
//
// Folder layout (namespace = MartinsWeb.<Feature>.<Models|Services|Pages>):
//   Common/          app shell (App, Routes, Layout), home/login pages, users and auth
//   Admin/           site-wide admin pages
//   PredictionGames/ prediction tournaments, games, countries, api-sports sync
//   TableTennis/     LGTF rankings, alt rankings, team and local tournaments
//   SecretSanta/     Secret Santa participants, draws and email sending
//   Feedback/        surveys (aptaujas) and suggestions (ieteikumi)
//   Games/           Tetris
//   Data/            AppDbContext shared by all features (Migrations/ next to it)

global using MartinsWeb.Data;
global using MartinsWeb.Common.Models;
global using MartinsWeb.Common.Services;
global using MartinsWeb.PredictionGames.Models;
global using MartinsWeb.PredictionGames.Services;
global using MartinsWeb.TableTennis.Models;
global using MartinsWeb.TableTennis.Services;
global using MartinsWeb.SecretSanta.Models;
global using MartinsWeb.SecretSanta.Services;
global using MartinsWeb.Feedback.Models;
global using MartinsWeb.Feedback.Services;
global using MartinsWeb.Games.Models;
global using MartinsWeb.Games.Services;
