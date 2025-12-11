const loginForm = document.getElementById('login-form');

const student = document.querySelector('#student');
const studentUser = document.getElementById('student-username-login');
const employeePassword = document.getElementById('student-password-login');

const consultant = document.querySelector('#consultant');
const consultantUser = document.getElementById('consultant-username-login');
const consultantPassword = document.getElementById('consultant-password-login');

const login = document.getElementById('login-button');

function changeFormDisplay() {
    if (student.checked) {
        loginForm.style.height = '600px';
        studentUser.hidden = false;
        studentPassword.hidden = false;
        consultantUser.hidden = true;
        consultantPassword.hidden = true;
        login.hidden = false;
    }
    else if (consultant.checked) {
        loginForm.style.height = '600px';
        studentUser.hidden = true;
        studentPassword.hidden = true;
        consultantUser.hidden = false;
        consultantPassword.hidden = false;
        login.hidden = false;
    }
}
