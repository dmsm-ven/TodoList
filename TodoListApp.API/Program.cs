using TodoListApp.API;

var app = ApiHostFactory.Create(args);
await app.RunAsync();
