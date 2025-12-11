using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.IO;
using FirebaseAdmin;
using FirebaseAdmin.Auth;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Firestore.V1;
using System.Collections.Generic;
using System.Threading.Tasks;


var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpContextAccessor();

// ===============================================
// 1. Firebase Admin SDK – Load JSON key
// ===============================================
var firebaseKeyPath = Path.Combine(
    Directory.GetCurrentDirectory(),
    "wwwroot",
    "firebase-adminsdk.json"
);

if (!File.Exists(firebaseKeyPath))
{
    throw new FileNotFoundException(
        $"Firebase service account key not found at: {firebaseKeyPath}\n" +
        "Please place your JSON key in 'wwwroot/firebase-adminsdk.json'"
    );
}

// Initialize Firebase Admin SDK
FirebaseApp.Create(new AppOptions
{
    Credential = GoogleCredential.FromFile(firebaseKeyPath)
});

// ===============================================
// 2. ONE-TIME ADMIN SETUP (RUN ONCE)
// ===============================================
bool runAdminSetup = false; // <- SET TO true ONLY ONCE
string adminEmail = "admin@gmail.com"; // <- CHANGE THIS to admin email to use
string adminPassword = "AdminPass123!";     // <- CHANGE THIS to set admin password       

if (runAdminSetup)
{
    Console.WriteLine("RUNNING ONE-TIME ADMIN SETUP...");

    try
    {
        // Try to get user
        var existingUser = await FirebaseAuth.DefaultInstance.GetUserByEmailAsync(adminEmail);
        Console.WriteLine($"User already exists: {existingUser.Uid}");

        // Set admin claim
        await FirebaseAuth.DefaultInstance.SetCustomUserClaimsAsync(existingUser.Uid, new Dictionary<string, object>
        {
            { "admin", true }
        });
        Console.WriteLine($"Admin claim set for {adminEmail}");
    }
    catch (FirebaseException ex) when (ex.Message.Contains("user-not-found"))
    {
        // Create user if not exists
        var userRecord = await FirebaseAuth.DefaultInstance.CreateUserAsync(new UserRecordArgs
        {
            Email = adminEmail,
            Password = adminPassword,
            DisplayName = "System Admin"
        });

        // Set admin claim
        await FirebaseAuth.DefaultInstance.SetCustomUserClaimsAsync(userRecord.Uid, new Dictionary<string, object>
        {
            { "admin", true }
        });

        Console.WriteLine($"Admin user created and claim set: {adminEmail} (UID: {userRecord.Uid})");
    }

    Console.WriteLine("ADMIN SETUP COMPLETE. Set runAdminSetup = false to disable.");
}
else
{
    Console.WriteLine("Admin setup skipped (runAdminSetup = false).");
}

// ===============================================
// 3. Firestore – Use SAME credentials
// ===============================================
var credential = GoogleCredential.FromFile(firebaseKeyPath);

builder.Services.AddSingleton(provider =>
{
    var clientBuilder = new FirestoreClientBuilder
    {
        Credential = credential
    };
    var client = clientBuilder.Build();
    return FirestoreDb.Create("postgraduateresearchsupport", client);
});

// ===============================================
// 4. MVC + Session
// ===============================================
builder.Services.AddControllersWithViews();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(20);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
//builder.Services.AddSignalR();

// ===============================================
// 5. Build & Run
// ===============================================
var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthorization();


app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();